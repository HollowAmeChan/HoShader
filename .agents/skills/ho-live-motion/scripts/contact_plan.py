"""Offline contact pass, after retargeting and before exporting a take for each actor.

Frame times are local seconds. A span is [start, full, release, end], sampled at the
source rate. Positions are metres. A pair shares one point or a two-point seam.
"""
from copy import deepcopy
import hashlib
from pathlib import Path
import re

import numpy as np
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d

from contact_reach import Reach
from contact_ik import Take, Limb, basis, inv, length, mul, unit, weights, meet, project, swing, fit_opening


def fields(item, allowed):
    if not isinstance(item, dict) or set(item)-set(allowed.split()):
        unknown = sorted(set(item)-set(allowed.split())) if isinstance(item, dict) else item
        raise ValueError("Unexpected contact options " + str(unknown))


def number(value, low, high):
    if isinstance(value,bool) or not isinstance(value,(int,float)):
        raise ValueError(f"Expected a number, got {value}")
    a = float(value)
    if not low <= a <= high:
        raise ValueError(f"Expected a number from {low} to {high}, got {value}")
    return a


def vec(x, n=3):
    if not isinstance(x,(list,tuple,np.ndarray)) or any(isinstance(v,(str,bool)) for v in x):
        raise ValueError(f"Expected {n} numeric components")
    a = np.array(x, float)
    if a.shape != (n,) or not np.isfinite(a).all():
        raise ValueError(f"Expected {n} finite components")
    return a


def track(keys, t, key):
    if not keys or not any(key in k for k in keys):
        return None
    if any(key not in k for k in keys):
        raise ValueError(f"Define {key} at every key or omit it")
    values = np.stack([vec(k[key]) for k in keys])
    if len(keys) == 1:
        return np.broadcast_to(values, (len(t), 3))
    times = np.array([k["t"] for k in keys], float)
    if not np.all(np.isfinite(times)) or np.any(np.diff(times) <= 0):
        raise ValueError("Contact keys require strictly increasing seconds")
    return PchipInterpolator(times, values)(np.clip(t, times[0], times[-1]))


def metrics(distances):
    x = np.asarray(distances)*1000
    return {k:round(float(v), 4) for k, v in
            zip(("min", "median", "p95", "max"), np.percentile(x, (0,50,95,100)))}


def frame(actors, space, count):
    if not space:
        return np.zeros((count, 3)), np.broadcast_to(np.eye(3), (count,3,3)), 1.
    name, joint = space.split(".",1)
    actor = actors[name]
    i = actor.index(joint)
    return actor.p[:, i].copy(), actor.r[:, i].copy(), actor.scale


class Effector:
    def __init__(self, actors, data, space, up, normal, ordinal):
        fields(data, "actor bone offset marker markers pole poleWeight twist smooth reserve flip surfaceNormal lead mirrorAcross follow")
        if any(k in data and type(data[k]) is not bool for k in ("follow","flip")):
            raise ValueError("follow and flip must be boolean")
        if "pole" in data and length(vec(data["pole"])) < 1.e-6:
            raise ValueError("Give a nonzero bend direction")
        name = data["actor"]
        actor = actors[name]
        self.id = name + "." + data["bone"]
        limb = self.limb = Limb(actor, data["bone"])
        self.options = {
            "pole":mul(space, unit(vec(data["pole"]))) if "pole" in data else None,
            "pole_weight":number(data.get("poleWeight", 1.),0,1),
            "twist":number(data.get("twist",.65),0,1),
            "lead":number(data.get("lead",1),1,8),
            "follow":data.get("follow",False),
            "smooth":number(data.get("smooth",.035),0,.5),
            "reserve":number(data.get("reserve",.0002),0,.1)}
        self.markers = []
        if "markers" in data:
            if "offset" in data or "marker" in data:
                raise ValueError("Use markers or a single marker")
            for m in data["markers"]:
                fields(m, "bone offset")
                self.markers.append(limb.marker(m.get("bone"), vec(m.get("offset",[0,0,0]))))
        elif data.get("marker") == "palm":
            # Palm skin depth and longitudinal distance must be calibrated for the model.
            offset = vec(data.get("offset", [0,.012,.035])) * actor.scale
            self.markers = [mul(inv(limb.q) @ limb.palm(), offset)]
        else:
            self.markers = [limb.marker(data.get("marker"), vec(data.get("offset",[0,0,0])))]
        if len(self.markers) not in (1,2):
            raise ValueError("Specify one contact marker or two ordered points")
        self.local = np.stack(self.markers, axis=1)
        self.q = limb.q.copy()
        if up is not None:
            if not limb.arm:
                raise ValueError("Palm orientation requires a hand. Use lock for a planted ankle.")
            if "mirrorAcross" in data:
                plane = mul(space,unit(vec(data["mirrorAcross"])))
                if np.any(length(plane) < .999):
                    raise ValueError("The mirror plane needs a normal")
                up = 2*project(up, plane)-up
                normal = 2*project(normal, plane)-normal
            sign = -1 if data.get("flip", ordinal != 0 and "mirrorAcross" not in data) else 1
            surface = unit(vec(data.get("surfaceNormal",[0,1,0])))
            if surface[1] <= 0:
                raise ValueError("The contact normal must point out of the palm")
            aligned = basis(project(np.array([0.,0.,1.]),surface),surface)
            self.q = basis(up, normal*sign) @ inv(aligned) @ inv(limb.palm()) @ limb.q
        elif "surfaceNormal" in data or "flip" in data or "mirrorAcross" in data:
            raise ValueError("Configure a surface only for oriented palms")

    def positions(self):
        t = self.limb.take
        k = self.limb.k
        return t.p[:, k, None] + mul(t.r[:, k, None], self.local)

    def align(self, axis, active):
        delta = self.local[:,1]-self.local[:,0]
        if np.min(length(delta[active])) < .0001:
            raise ValueError("Coincident seam markers")
        self.q = swing(mul(self.q, delta), axis) @ self.q

    def offset(self):
        return mul(self.q, self.local.mean(axis=1))


def interval(t, value):
    a,b,c,d = span = vec(value,4)
    if not (0 <= a <= b <= c <= d <= t[-1]+.00002 and d > a):
        raise ValueError(f"Invalid local contact range {span} for {t[-1]:.4f}s")
    snapped = t.copy()
    for edge in span:
        snapped[np.abs(t-edge) < 1e-5] = edge
    hold = (snapped >= b) & (snapped <= c)
    if not np.any(hold):
        raise ValueError("No active hold sample. Check clip rate and span.")
    return span, snapped, hold


def point_set(actors, end):
    # Recompute real distal locations after all passes, including floor corrections
    # and float32 serialization. The solver's internal target is not a measurement.
    marker = {k:v for k,v in end.items() if k in ("actor","bone","marker","markers","offset")}
    return Effector(actors,marker,np.eye(3),None,None,0).positions()


def fit_height(actor, name, config, contacts):
    """Choose ONE stage-Y correction, preserving the original rise/fall and horizontal travel.

    Each planted foot constrains the pelvis by a sphere centered at its target ankle.
    Intersect all vertical slices of those spheres, honoring the user's shift budget.
    A typical support height limits the influence of individual noisy foot samples.
    """
    fields(config, "limitMm kneeMarginMm")
    budget = number(config["limitMm"], 0, 2000)*.001
    bend = number(config.get("kneeMarginMm",3.), 0, 100)*.001
    lower, upper = -budget, budget
    samples, impossible = [], 0
    for item in contacts:
        if "lock" not in item or "ground" not in item or len(item["ends"]) != 1:
            continue
        end = item["ends"][0]
        if end["actor"] != name or end["bone"] not in ("LeftFoot","RightFoot"):
            continue
        span, _, hold = interval(actor.t,item["span"])
        ref = round(number(item["lock"],span[0],span[3])*actor.fps)
        limb = Limb(actor,end["bone"])
        points = point_set({name:actor},end)
        ground = number(item["ground"],-1e4,1e4)
        samples.extend(ground-points[hold,0,1])
        # The ankle's orientation is fixed to the lock sample during support.
        target = limb.c[ref].copy()
        target[1] += ground-points[ref,0,1]
        offset = target-limb.a[hold]
        margin = max(bend,number(end.get("reserve",.0002),0,.1))
        radius = np.maximum(limb.reach[hold]-margin,0.)
        square = radius**2 - offset[:,0]**2 - offset[:,2]**2
        impossible += int(sum(square < 0))
        height = np.sqrt(np.maximum(0.,square))
        lower = max(lower,float(np.max(offset[:,1]-height)))
        upper = min(upper,float(np.min(offset[:,1]+height)))
    if not samples:
        raise ValueError(f"{name} height fitting needs a foot lock and ground")
    median = float(np.median(samples))
    shift = np.clip(median,lower,upper) if lower <= upper else np.clip((lower+upper)*.5,-budget,budget)
    if abs(shift) > 1e-8:
        actor.p[:,:,1] += shift
        actor.active[:] = True
    return dict(supportSamples=len(samples), medianCorrectionMm=round(median*1000,4),
                stageYmm=round(float(shift)*1000,4), limitMm=budget*1000,
                horizontalMisses=impossible, withinReach=bool(lower<=upper and impossible==0))


def solve_pass(actors, contact, occupied, probes=None, original_cast=None, advice=None):
    fields(contact, "name span space ends keys lock ground balance weight toleranceMm project centerToleranceMm fitOpening separate")
    name = contact["name"]
    if not isinstance(name,str) or not name.strip():
        raise ValueError("Name each contact")
    spec = contact["ends"]
    if not isinstance(spec,list) or len(spec) not in (1,2):
        raise ValueError("Each contact needs one or two ends")
    dancer = actors[spec[0]["actor"]]
    t = dancer.t
    span, snapped, hold = interval(t,contact["span"])
    a,b,c,d = span
    envelope = weights(snapped, span)
    weight = envelope*number(contact.get("weight",1.),1e-8,1)
    origin, space, scale = frame(actors, contact.get("space"), len(t))
    keys = contact.get("keys",[])
    if not isinstance(keys,list):
        raise ValueError("Contact keys must be a list")
    for k in keys:
        fields(k, "t at up normal axis")
        if not k or not set(k) - {"t"}:
            raise ValueError("Empty contact key")
        if len(keys)>1 or "t" in k:
            number(k["t"],-1e5,1e5)
    if "project" in contact and (type(contact["project"]) is not bool or len(spec)!=2):
        raise ValueError("project is a boolean for paired targets")
    at, up, normal, axis = (track(keys, snapped, k) for k in ("at","up","normal","axis"))
    if at is not None:
        at = origin + mul(space, at*scale)
    if (up is None) != (normal is None):
        raise ValueError("Palm targeting requires both up and normal")
    if up is not None:
        up,normal = mul(space, up), mul(space, normal)
    ends = [Effector(actors,s,space,up,normal,i) for i,s in enumerate(spec)]
    count = len(ends[0].markers)
    if any(len(e.markers) != count for e in ends):
        raise ValueError("Contact points must correspond")
    if (count == 2) != (axis is not None):
        raise ValueError("Use axis with two ordered markers on each hand")
    incoming = [e.positions() for e in ends]
    opening = None
    if "fitOpening" in contact:
        config = contact["fitOpening"]
        fields(config,"balance maxDegrees")
        if count!=2 or len(ends)!=2 or not all(e.limb.arm for e in ends):
            raise ValueError("fitOpening needs two ordered finger points on each of two hands")
        ratio = number(config.get("balance",.5),0,1)
        limit = number(config.get("maxDegrees",7),0,25)
        sizes = [length(point[:,1]-point[:,0]) for point in incoming]
        target = (1.-ratio)*sizes[0]+ratio*sizes[1]
        turns = [fit_opening(e.limb,s["markers"],pos,target,weight,limit)
                 for e,s,pos in zip(ends,spec,incoming)]
        ends = [Effector(actors,s,space,up,normal,i) for i,s in enumerate(spec)]
        fitted = [length(p[:,1]-p[:,0]) for p in (e.positions() for e in ends)]
        opening = dict(beforeMm=metrics(np.abs(sizes[0]-sizes[1])[hold]),
                       afterMm=metrics(np.abs(fitted[0]-fitted[1])[hold]), maxDegrees=turns)
    for e in ends:
        used = occupied.setdefault(e.id, np.zeros(len(t),bool))
        if np.any(used & (weight > 0)):
            raise ValueError(f"Contact {name} overlaps another solve on {e.id}")
        used |= weight > 0
        if count == 2:
            if np.any(length(axis)<1e-6):
                raise ValueError("Seam axis cannot vanish")
            e.align(mul(space, unit(axis)), weight > 0)
    original = incoming
    if "lock" in contact:
        if keys or len(ends) != 1 or contact.get("space") or count != 1:
            raise ValueError("A plant locks one marker in world space without keys")
        index = round(number(contact["lock"], a,d)*dancer.fps)
        at = np.tile(original[0][index,0], (len(t),1))
        if "ground" in contact:
            at[:,1] = number(contact["ground"], -1e4, 1e4)
        ends[0].q[:] = ends[0].limb.q[index]
    elif "ground" in contact:
        raise ValueError("Use ground with lock")
    if at is None:
        if len(ends) != 2:
            raise ValueError("A single end requires at or lock")
        w = number(contact.get("balance",.5),0,1)
        at = ((1-w)*original[0]+w*original[1]).mean(axis=1)
    elif "balance" in contact:
        raise ValueError("Balance only selects a midpoint when at is absent")
    desired = at.copy()
    if advice is not None:
        advice.add(contact,ends,desired,hold)
    if len(ends) == 2 and contact.get("project",True):
        centers = [e.limb.a + e.offset() for e in ends]
        radii = [e.limb.reach - np.minimum(e.limb.reach*.05,e.options["reserve"]) for e in ends]
        at = meet(at,*centers,*radii)
    # Bias the two transition arcs apart. A second retarget of an existing pair can
    # already be on the wrong side of the shared point just outside the hold.
    separate = None
    if "separate" in contact:
        value = vec(contact["separate"])
        if len(ends) != 2 or length(value) < 1.e-7:
            raise ValueError("separate needs a pair and a nonzero vector from first to second")
        separate = mul(space,value*scale)
    residuals = []
    for i,e in enumerate(ends):
        destination = at-e.offset()
        if separate is not None:
            # Limb.pose blends by weight. Total gap is 4*w*(1-w) at full strength.
            destination += (2 if i else -2) * (1-envelope[:,None]) * separate
        residuals.append(e.limb.pose(destination, e.q, weight, **e.options))
    tolerance = number(contact.get("toleranceMm",3),0,1e6)
    center_limit = number(contact["centerToleranceMm"],0,1e6) if "centerToleranceMm" in contact else None
    if original_cast is not None:
        original = [point_set(original_cast,s) for s in spec]
    def distances(points):
        return length(points[0]-(points[1] if len(points)==2 else desired[:,None]))[hold]
    before = distances(original)
    report = dict(name=name, ends=[e.id for e in ends], span=span.tolist(), holdSamples=int(sum(hold)),
                  beforeMm=metrics(before), shiftMm=metrics(length(at[hold]-desired[hold])),
                  maxReachMissMm=round(float(np.max(np.array(residuals)[:,hold]))*1000,4),
                  toleranceMm=tolerance, centerToleranceMm=center_limit)
    if opening is not None:
        report["opening"] = opening
    def verify(poses):
        actual = [point_set(poses,s) for s in spec]
        if opening is not None:
            sizes = [length(p[:,1]-p[:,0]) for p in actual]
            opening["afterMm"] = metrics(np.abs(sizes[0]-sizes[1])[hold])
        after = distances(actual)
        peak = np.max(after,axis=1)
        center = np.max([length(x.mean(axis=1)-desired)[hold] for x in actual],axis=0)
        missed = peak*1000>tolerance
        if center_limit is not None:
            missed |= center*1000>center_limit
        report.update(afterMm=metrics(after), centerErrorMm=metrics(center),
                      points=[dict(beforeMm=metrics(u), afterMm=metrics(v)) for u,v in zip(before.T,after.T)],
                      worstSecond=round(float(t[hold][np.argmax(peak)]),6),
                      missedSamples=int(sum(missed)), met=bool(not missed.any()))
        fades = (envelope > 0) & ~hold
        if separate is not None and fades.any():
            def gap(pair):
                signed = np.sum((pair[1]-pair[0])*unit(separate)[:,None],axis=-1)
                return signed[fades].min(axis=1)*1000
            edge = gap(actual)
            crossings = int(sum(edge < -tolerance))
            report["transition"] = dict(samples=int(sum(fades)), minBeforeMm=round(float(gap(original).min()),4),
                                        minAfterMm=round(float(edge.min()),4), crossedSamples=crossings,
                                        worstSecond=round(float(t[fades][np.argmin(edge)]),6))
            report["met"] &= crossings == 0
    if probes is None:
        verify(actors)
    else:
        probes.append(verify)
    return report


def clearance(actors, item, final=False, measure=False):
    """Apply floor support to the ankle only. Preserve the input yaw and free toe motion."""
    fields(item, "actor bone sole pads ground clearanceMm softenMs")
    actor = actors[item["actor"]]
    leg = Limb(actor, item["bone"])
    if leg.arm:
        raise ValueError("Specify a foot for floor support")
    def bottom(joint, points):
        cloud = np.asarray(points,float)
        if cloud.ndim != 2 or cloud.shape[1] != 3 or not 1 <= len(cloud) <= 4096 or not np.isfinite(cloud).all():
            raise ValueError("Provide sole points in local metres")
        low = np.concatenate([(v @ cloud.T).min(axis=1)
                              for v in np.array_split(actor.r[:,joint,1], 1+len(leg.q)//384)])
        return actor.p[:,joint,1] + low*actor.scale
    low = bottom(leg.k,item["sole"])
    # A foot proxy cannot follow a separately animated toe. Use extra contact
    # patches in descendant frames and move the entire chain by the worst gap.
    for pad in item.get("pads",[]):
        fields(pad,"bone points")
        joint = actor.index(pad["bone"])
        if joint not in actor.subtree(leg.k):
            raise ValueError("Sole patches must follow the selected foot or its descendants")
        low = np.minimum(low,bottom(joint,pad["points"]))
    ground = number(item.get("ground",0),-1e4,1e4)
    margin = number(item.get("clearanceMm",.3),0,100)*.001
    sigma = number(item.get("softenMs",30),0,200)*.001*actor.fps
    before = low-ground
    if measure:
        return dict(minBeforeMm=round(float(before.min())*1000,4), met=bool(np.min(before)>=-.00005))
    need = np.maximum((0 if final else margin)-before,0.)
    correction = need
    if sigma > 0 and not final:
        filtered = gaussian_filter1d(need,sigma,mode="nearest")
        correction = np.maximum(need,filtered)
    target = leg.c.copy()
    target[:,1] += correction
    weight = (correction > 1.e-8).astype(float)
    if weight.any():
        leg.pose(target,leg.q,weight,smooth=0,reserve=0.)
    after = before + actor.p[:,leg.k,1] - leg.c[:,1]
    return dict(actor=item["actor"],bone=leg.name, samplesMoved=int(sum(weight)),
                minBeforeMm=round(float(before.min())*1000,4),minAfterMm=round(float(after.min())*1000,4),
                maxLiftMm=round(float(np.max(after-before))*1000,4),
                met=bool(np.min(after) >= -.00005))


def check_output(actor, saved):
    """Round-trip the on-disk sample stream. Check locality, rigidity and finite rotations."""
    if actor.names != saved.names or not np.array_equal(actor.parents,saved.parents):
        raise ValueError("Skeleton changed")
    if actor.raw.shape != saved.raw.shape or actor.fps != saved.fps or not np.array_equal(actor.rest, saved.rest):
        raise ValueError("Rest pose or sample clock changed")
    if not np.array_equal(actor.raw[~actor.active], saved.raw[~actor.active]):
        raise ValueError("An unselected sample changed")
    bones = np.flatnonzero(actor.parents >= 0)
    def lengths(t):
        return length(t.raw[:, bones, :3] - t.raw[:, t.parents[bones], :3])
    drift = float(np.max(np.abs(lengths(saved)-lengths(actor))))*1000
    if drift > .05:
        raise ValueError(f"Segment length drift {drift:.6f} mm")
    return dict(samples=len(saved.t), joints=len(actor.names), fps=actor.fps,
                activeSamples=int(actor.active.any(axis=1).sum()), untouchedExact=True,
                maxLengthChangeMm=round(drift,6))


def fingerprint(path):
    with open(path,"rb") as f:
        return hashlib.file_digest(f,"sha256").hexdigest()


def validate(plan):
    fields(plan,"version actors contacts floors")
    cast = plan.get("actors")
    if type(plan.get("version")) is not int or plan["version"]!=1 or not isinstance(cast,dict) or not cast:
        raise ValueError("A version 1 contact plan needs actors")
    for key in ("contacts","floors"):
        if not isinstance(plan.get(key,[]),list):
            raise ValueError(f"{key} must be an array")
    if not (plan.get("contacts") or plan.get("floors")):
        raise ValueError("Provide contacts or floors")
    names = set()
    for name,data in cast.items():
        fields(data,"source model bind rig take range fps anchor scale yaw bones fitHeight")
        if (not re.fullmatch(r"[A-Za-z0-9_\u3400-\u9fff-]{1,64}", name) or name.casefold() in names or
                re.fullmatch(r"(con|prn|aux|nul|com[0-9]|lpt[0-9])", name, re.I)):
            raise ValueError("Use unique, file-safe actor names")
        if not isinstance(data.get("source"),str) or not data["source"]:
            raise ValueError(f"Missing source for {name}")
        names.add(name.casefold())
    if any(not isinstance(x,dict) for x in plan.get("contacts",[])+plan.get("floors",[])):
        raise ValueError("Expected contact and floor objects")
    floors = [(m["actor"],m["bone"]) for m in plan.get("floors",[])]
    if len(floors) != len(set(floors)):
        raise ValueError("Choose one sole per foot")


def solve(plan, paths, folder, playback=None):
    validate(plan)
    def read(name,path):
        data=plan["actors"][name]
        return Take(path, vec(data.get("anchor",[0,0,0])),number(data.get("yaw",0),-3600,3600),
                    number(data.get("scale",1),.0001,100), data.get("bones"))
    actors = {n:read(n,paths[n]) for n in plan["actors"]}
    first = next(iter(actors.values()))
    if any(len(t.t)!=len(first.t) or abs(t.t[-1]-first.t[-1])>1e-5 for t in actors.values()):
        raise ValueError("Synchronize the input clocks, frame counts and rates before solving")
    occupied, probes, height = {}, [], {}
    contacts = plan.get("contacts",[])
    originals = None
    if plan.get("floors") or any("fitHeight" in x for x in plan["actors"].values()):
        originals = {n:read(n,paths[n]) for n in actors}
    for name,data in plan["actors"].items():
        if "fitHeight" in data:
            height[name] = fit_height(actors[name],name,data["fitHeight"],contacts)
    floors = [clearance(actors,item) for item in plan.get("floors",[])]
    advice = Reach()
    results = [solve_pass(actors,item,occupied,probes,originals,advice) for item in contacts]
    for item,report in zip(plan.get("floors",[]),floors):
        last = clearance(actors,item,True)
        report.update(minAfterMm=last["minAfterMm"], postLiftMm=last["maxLiftMm"], met=last["met"])
    info, saved = {}, {}
    for name,actor in actors.items():
        dst = Path(folder)/(name+".hotake")
        actor.write(dst)
        saved[name] = read(name,dst)
        item = check_output(actor,saved[name])
        item["placement"] = dict(anchor=actor.origin.tolist(),yaw=plan["actors"][name].get("yaw",0),
                                 scale=actor.scale)
        info[name] = dict(**item, takeSha256=fingerprint(paths[name]), outputSha256=fingerprint(dst))
        if name in height:
            info[name]["fitHeight"] = height[name]
    for verify in probes:
        verify(saved)
    for item,report in zip(plan.get("floors",[]),floors):
        final = clearance(saved,item,measure=True)
        report.update(minAfterMm=final["minBeforeMm"],met=final["met"])
    report = dict(ok=True, verified=True, met=all(r["met"] for r in results+floors),
                  actors=info, contacts=deepcopy(results), floors=floors)
    suggestion = advice.report()
    if suggestion:
        report["reachOptions"] = suggestion
    if playback is not None:
        # Measure the actual Unity Humanoid replay, not just the pre-bake targets.
        replay = {n:read(n,playback(n,p.path)) for n,p in saved.items()}
        for n,actor in replay.items():
            if (actor.names != saved[n].names or actor.t.shape != first.t.shape or
                    abs(actor.t[-1]-first.t[-1])>1e-5):
                raise ValueError("Reimport changed the skeleton or sample clock of " + n)
        for verify in probes:
            verify(replay)
        feet = [dict(actor=m["actor"], bone=m["bone"], **clearance(replay,m,measure=True))
                for m in plan.get("floors",[])]
        report["playback"] = dict(contacts=results,floors=feet,met=all(r["met"] for r in results+feet))
        report["met"] &= report["playback"]["met"]
    return report
