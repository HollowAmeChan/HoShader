"""Report static reach alternatives without moving paths, clips or actor slots."""
import numpy as np
from scipy.optimize import minimize


def candidate(deltas, radii, axes):
    """Nearest constant displacement inside the outer reach balls at all held samples.

    A vertical dimension is excluded for a stage offset. Excluding it restricts each
    ball to its horizontal slice. This is a feasibility hint, not a collision solve.
    """
    d = np.vstack(deltas)
    r = np.concatenate(radii)
    limit = max(0.,float(np.max(np.linalg.norm(d,axis=1)-r)))
    if limit < 1.e-6:
        return dict(feasible=True,deltaM=[0.]*len(axes),excessMm=0.)
    center = d[:,axes]
    fixed = np.delete(d,axes,axis=1)
    sq = r*r - np.sum(fixed*fixed,axis=1)
    result = dict(feasible=False,excessMm=round(1000*limit,3))
    if np.any(sq < -1e-9):
        return result
    def room(x):
        return sq - np.sum((center-x)**2,axis=1)
    search = minimize(lambda x:.5*np.dot(x,x), np.zeros(len(axes)), jac=lambda x:x,
                      method="SLSQP",constraints=[dict(type="ineq",fun=room,jac=lambda x:2*(center-x))],
                      options={"maxiter":80,"ftol":1e-12})
    # The returned vector is only a suggestion. Check feasibility directly,
    # including the boundary case where SLSQP stops at machine precision.
    if np.isfinite(search.x).all() and float(np.min(room(search.x))) >= -1.e-9:
        result.update(feasible=True,deltaM=np.round(search.x,7).tolist())
    return result


class Reach:
    """Collect requested ankle-independent paired hand targets before projection."""
    def __init__(self):
        self.roles = {}
        self.events = []
        self.bend = .005
        self.needed = set()
        self.index = -1

    def add(self, contact, ends, desired, hold):
        self.index += 1
        # A movable space or a midpoint would itself change when an actor moved.
        if (len(ends)!=2 or contact.get("space") or not contact.get("keys") or
                "at" not in contact["keys"][0] or not all(e.limb.arm for e in ends)):
            return
        differences, radii = [], []
        need = False
        for config,end in zip(contact["ends"],ends):
            who=config["actor"]
            d=(desired-end.limb.a-end.offset())[hold]
            reserve = end.options["reserve"]
            r=end.limb.reach[hold]-max(self.bend,reserve)
            if np.any(np.linalg.norm(d,axis=1)>end.limb.reach[hold]-reserve+1e-6):
                need=True
                self.needed.add(who)
            differences.append(d)
            radii.append(r)
            self.roles.setdefault(who,[]).append((d,r))
        if need:
            self.events.append(dict(name=contact["name"],index=self.index,keyShiftXYZ=candidate(
                [-d for d in differences],radii,[0,1,2])))

    def report(self):
        if not self.needed:
            return None
        roles={}
        for name in sorted(self.needed):
            deltas,radii=zip(*self.roles[name])
            roles[name]=candidate(deltas,radii,[0,2])
        return dict(applied=False,bendMarginMm=1000*self.bend,actorShiftXZ=roles,events=self.events)



def adapt(plan, options, policy, limit):
    """Opt-in, all-or-none adjustment. The next pass checks the actual new clips.

    Keep target trajectories rigid over time and never move actors in target mode.
    A placement is an external parent, never an extra translation on the clip.
    """
    result = dict(policy=policy, limitMm=limit, applied=False, feasible=True)
    if not options:
        return result
    result["proposals"] = options
    if policy == "targets":
        rows = [(plan["contacts"][e["index"]], e["keyShiftXYZ"]) for e in options["events"]]
    elif policy == "placement":
        rows = [(plan["actors"][who],move) for who,move in options["actorShiftXZ"].items()]
    else:
        raise ValueError("Unknown reach fitting policy")
    if any(not m["feasible"] for _,m in rows):
        return dict(result,feasible=False,reason="No common displacement within reach")
    largest = max(float(np.linalg.norm(m["deltaM"]))*1000 for _,m in rows)
    result["maxMm"] = round(largest,4)
    if limit is not None and largest>limit+1.e-6:
        return dict(result,feasible=False,reason="Required displacement exceeds the limit")
    for item, move in rows:
        if policy == "targets":
            for key in item["keys"]:
                key["at"] = (np.asarray(key["at"]) + move["deltaM"]).tolist()
        else:
            x,z = move["deltaM"]
            item["anchor"] = (np.asarray(item.get("anchor",[0,0,0])) + [x,0,z]).tolist()
    result["applied"] = True
    return result
