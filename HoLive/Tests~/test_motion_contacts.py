"""Offline regressions for the HoLive target-rig contact pass. Run with numpy and scipy."""
import json
from pathlib import Path
import struct
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / ".agents/skills/ho-live-motion/scripts"))
from ho_motion import perform, parser
from motion_host import Host, settings

try:
    import numpy as np
    from contact_ik import Take, inv, length, mul, rotation_step, exp, log, meet
    from contact_plan import solve
except ModuleNotFoundError as err:
    if err.name not in ("numpy","scipy"):
        raise
    np = None


def fixture(path, *, fps=30, swing=0.0, length_factor=1., reverse=True, alias=False):
    rows = [("Hips",None,[0,.94,0]),("Head","Hips",[0,1.5,0])]
    for side,x in (("Left",-.13),("Right",.13)):
        rows.extend([
            (side+"UpperArm","Hips",[x,1.29,0]),
            (side+"LowerArm",side+"UpperArm",[x,1.29-.20*length_factor,.24*length_factor]),
            (side+"Hand",side+"LowerArm",[x,1.29-.10*length_factor,.48*length_factor]),
            (side+"UpperLeg","Hips",[x,.92,0]),
            (side+"LowerLeg",side+"UpperLeg",[x,.52,.13]),
            (side+"Foot",side+"LowerLeg",[x,.12,0]),
            (side+"Toes",side+"Foot",[x,.058,.12])])
        for digit,dx,dy in (("Thumb",-.02,-.026),("Index",-.02,.029),("Middle",0,0),("Little",.024,.005)):
            previous=side+"Hand"
            for i,part in enumerate(("Proximal","Intermediate","Distal")):
                name=side+digit+part
                rows.append((name,previous,[x+dx,1.29-.10*length_factor+dy,.48*length_factor+.046+.021*i]))
                previous=name
    if reverse:
        rows.reverse()
    ids={r[0]:i for i,r in enumerate(rows)}
    pose=np.array([[*v,0,0,0,1] for _,_,v in rows],dtype="<f4")
    body=np.tile(pose[None],(61,1,1))
    body[:,:,0]+=np.linspace(0,swing,len(body))[:,None]
    body[:,:,1]+=np.sin(np.linspace(0,2*np.pi,len(body)))[:,None]*.004
    names={}
    with path.open("xb") as out:
        out.write(b"HOTAKE01"+struct.pack("<iif",len(rows),len(body),fps))
        for (name,parent,v),rest in zip(rows,pose):
            names[name] = ("j"+str(ids[name])) if alias else name
            b=names[name].encode()
            out.write(struct.pack("<i",len(b))+b+struct.pack("<i7f",ids.get(parent,-1),*rest))
        body.tofile(out)
    return names


def end(who,side="Left"):
    return {"actor":who,"bone":side+"Hand","marker":"palm","offset":[0,.01,.035]}


def couple():
    return dict(name="hands",span=[0,.5,1.5,2],ends=[end("A","Right"),end("B")],
                keys=[dict(at=[0,1.20,.24],up=[0,1,0],normal=[1,0,0])],toleranceMm=.01)


def two_points():
    c=couple()
    for item,side in zip(c["ends"],["Right","Left"]):
        item.pop("marker")
        item.pop("offset")
        item["markers"]=[dict(bone=side+d+"Distal",offset=[0,0,.012]) for d in ("Thumb","Index")]
    c["keys"][0]["axis"]=[0,1,0]
    return c


def plant(y=0):
    return dict(name="plant",span=[0,.3,1.5,2.],ends=[dict(actor="A",bone="LeftFoot",offset=[0,-.1,0])],
                ground=y,lock=1.,toleranceMm=.05)


@unittest.skipIf(np is None,"requires numpy and scipy")
class ContactChecks(unittest.TestCase):
    def setUp(self):
        space=tempfile.TemporaryDirectory()
        self.addCleanup(space.cleanup)
        self.root=Path(space.name)
        self.paths={k:self.root/(k+".hotake") for k in "AB"}
        fixture(self.paths["A"],swing=.012)
        fixture(self.paths["B"],length_factor=.88,reverse=False)
        self.cast=dict(A=dict(source="A.hotake",anchor=[-.35,0,0],yaw=15),
                       B=dict(source="B.hotake",anchor=[.35,0,0],scale=.90,yaw=-11))

    def run_plan(self,contacts,tag="work",floors=None,playback=None):
        folder=self.root/tag
        folder.mkdir()
        return solve(dict(version=1,actors=self.cast,contacts=contacts,floors=floors or []),
                     self.paths,folder,playback=playback)

    def test_duet_different_proportions_and_parent_order(self):
        r=self.run_plan([couple()])
        self.assertTrue(r["verified"] and r["met"])
        contact=r["contacts"][0]
        self.assertEqual(contact["holdSamples"],31)
        self.assertGreater(contact["beforeMm"]["min"],100)
        self.assertLess(contact["afterMm"]["max"],.001)
        for key in self.cast:
            a=Take(self.paths[key])
            b=Take(self.root/"work"/(key+".hotake"))
            changed=a.subtree(a.index("RightUpperArm" if key=="A" else "LeftUpperArm"))
            untouched=np.setdiff1d(np.arange(len(a.names)),changed)
            np.testing.assert_array_equal(a.raw[:,untouched],b.raw[:,untouched])
            np.testing.assert_array_equal(a.raw[[0,-1]],b.raw[[0,-1]])
            self.assertLess(r["actors"][key]["maxLengthChangeMm"],.001)
            wrist=a.index("RightHand" if key=="A" else "LeftHand")
            tip=a.index("RightIndexDistal" if key=="A" else "LeftIndexDistal")
            def relative(t):
                return mul(inv(t.r[:,wrist]),t.p[:,tip]-t.p[:,wrist])
            np.testing.assert_allclose(relative(a),relative(b),atol=2.e-7)

    def test_aim_in_head_space_and_local_aliases(self):
        path=self.root/"generic.hotake"
        self.cast["A"]["bones"]=fixture(path,alias=True,swing=.1)
        self.paths["A"]=path
        c=dict(name="cheek",span=[.2,.6,1.8,2],space="A.Head",ends=[dict(actor="A",bone="LeftHand")],
               keys=[dict(t=.65,at=[-.06,-.12,.18]),dict(t=1.,at=[-.04,-.14,.16])])
        self.assertTrue(self.run_plan([c])["met"])
        t=Take(self.root/"work/A.hotake",bones=self.cast["A"]["bones"])
        np.testing.assert_allclose(t.p[32,t.index("LeftHand")]-t.p[32,t.index("Head")],[-.04,-.14,.16],atol=1.e-6)

    def test_pair_projection_and_absolute_tolerance_are_distinct(self):
        event=couple()
        event["keys"][0]["at"]=[1,1.05,1.4]
        r=self.run_plan([event])["contacts"][0]
        self.assertTrue(r["met"])
        self.assertGreater(r["shiftMm"]["median"],250)
        event["centerToleranceMm"]=20
        self.assertFalse(self.run_plan([event],"center")["met"])
        event["project"]=False
        raw=self.run_plan([event],"raw")["contacts"][0]
        self.assertFalse(raw["met"])
        self.assertGreater(raw["maxReachMissMm"],100)

    def test_disjoint_reach_reports_misses(self):
        self.cast["B"]["anchor"][0]=2.4
        r=self.run_plan([couple()])
        self.assertTrue(r["verified"])
        self.assertFalse(r["met"])
        self.assertEqual(r["contacts"][0]["missedSamples"],31)
        self.assertGreater(r["contacts"][0]["afterMm"]["min"],500)

    def test_opening_fit_preserves_lengths_and_primary_pose(self):
        item=two_points()
        r=self.run_plan([item])
        self.assertFalse(r["met"])
        before=Take(self.root/"work/A.hotake")
        item["fitOpening"]=dict(maxDegrees=8,balance=0)
        r=self.run_plan([item],"fit")
        self.assertTrue(r["met"])
        self.assertLess(r["contacts"][0]["opening"]["afterMm"]["max"],.002)
        np.testing.assert_array_equal(before.raw,Take(self.root/"fit/A.hotake").raw)
        item["fitOpening"]["maxDegrees"]=.1
        self.assertFalse(self.run_plan([item],"capped")["met"])

    def test_floor_uses_toe_joint_and_checks_serialized_result(self):
        floor=dict(actor="A",bone="LeftFoot",sole=[[0,-.1,0]],clearanceMm=.3,softenMs=15)
        self.assertTrue(self.run_plan([plant()],floors=[floor])["met"])
        floor["pads"]=[dict(bone="LeftToes",points=[[0,-.069,0]])]
        r=self.run_plan([plant()],"toe",[floor])
        self.assertFalse(r["met"])
        self.assertTrue(r["floors"][0]["met"])
        self.assertGreater(r["floors"][0]["postLiftMm"],20)
        self.assertGreater(r["contacts"][0]["afterMm"]["max"],20)

    def test_bounded_height_fit_keeps_horizontal_motion(self):
        self.assertFalse(self.run_plan([plant(-.08)])["met"])
        self.cast["A"]["fitHeight"]=dict(limitMm=125)
        fit=self.run_plan([plant(-.08)],"fit")
        self.assertTrue(fit["met"])
        ref=Take(self.paths["A"])
        out=Take(self.root/"fit/A.hotake")
        delta=out.p[:,out.index("Hips")]-ref.p[:,ref.index("Hips")]
        np.testing.assert_allclose(delta[:,[0,2]],0.,atol=2.e-7)
        self.assertLess(np.ptp(delta[:,1]),1.e-6)
        self.assertLess(delta[0,1],-.04)
        self.cast["A"]["fitHeight"]["limitMm"]=5
        r=self.run_plan([plant(-.08)],"limited")
        self.assertFalse(r["met"])
        self.assertGreaterEqual(r["actors"]["A"]["fitHeight"]["stageYmm"],-5)

    def test_recommendation_does_not_move_actors(self):
        c=couple()
        self.cast["B"]["anchor"][0]=.73
        original=json.dumps(self.cast)
        c["centerToleranceMm"]=.2
        r=self.run_plan([c])
        self.assertFalse(r["met"])
        self.assertEqual(original,json.dumps(self.cast))
        opts=r["reachOptions"]
        self.assertFalse(opts["applied"])
        self.assertTrue(opts["actorShiftXZ"]["B"]["feasible"])
        move=opts["actorShiftXZ"]["B"]["deltaM"]
        self.cast["B"]["anchor"][0]+=move[0]
        self.cast["B"]["anchor"][2]+=move[1]
        self.assertTrue(self.run_plan([c],"moved")["met"])

    def test_transition_gap_is_checked_separately_from_hold(self):
        r=self.run_plan([dict(couple(),separate=[.05,0,0])])["contacts"][0]
        self.assertTrue(r["met"])
        self.assertEqual(r["transition"]["samples"],28)
        self.assertEqual(r["transition"]["crossedSamples"],0)
        original=self.run_plan([couple()],"base")
        baseline=Take(self.root/"base/A.hotake")
        spaced=Take(self.root/"work/A.hotake")
        # Elbow smoothing can use the neighbouring fades. Wrist and finger targets must stay fixed.
        hand=baseline.subtree(baseline.index("RightHand"))
        np.testing.assert_array_equal(baseline.raw[15:46,hand],spaced.raw[15:46,hand])
        self.assertLess(spaced.p[7,spaced.index("RightHand"),0],baseline.p[7,baseline.index("RightHand"),0]-.02)
        reverse=self.run_plan([dict(couple(),separate=[-.05,0,0])],"reverse")["contacts"][0]
        self.assertFalse(reverse["met"])
        self.assertEqual(reverse["missedSamples"],0)
        self.assertGreater(reverse["transition"]["crossedSamples"],0)
        self.assertEqual(original["contacts"][0]["afterMm"],r["afterMm"])

    def test_seam_can_close_outside_the_edited_range(self):
        # The actor made a pinch earlier in the source. A coincidence there must
        # not invalidate the later two-point hold.
        for who,path in self.paths.items():
            t=Take(path)
            prefix="Right" if who=="A" else "Left"
            joint=t.index(prefix+"IndexDistal")
            t.p[0,joint]=t.p[0,t.index(prefix+"ThumbDistal")]
            t.active[0,joint]=True
            self.paths[who]=self.root/(who+"-pinch.hotake")
            t.write(self.paths[who])
        event=two_points()
        event["fitOpening"]=dict(maxDegrees=8)
        result=self.run_plan([event])
        self.assertTrue(result["met"])
        for who in self.paths:
            check=Take(self.root/"work"/(who+".hotake"))
            original=Take(self.paths[who])
            np.testing.assert_array_equal(check.raw[0],original.raw[0])

    def test_optional_reach_fit_replay_and_budget(self):
        host=Host(settings())
        host.path=self.root/"avoid"
        self.cast["B"]["anchor"][0]=.73
        file=self.root/"source.json"
        file.write_text(json.dumps(dict(version=1,actors=self.cast,contacts=[dict(couple(),centerToleranceMm=.2)])))
        before=file.read_bytes()
        def make(folder,src="source.json",**opts):
            return perform(host,dict(action="contact",plan=src,strict=True,out=folder,**opts),self.root)
        unmet=make("too-small",fit_reach="placement",limit_mm=.1)
        self.assertFalse(unmet["ok"] or unmet["reachFit"]["applied"])
        for policy in ("targets","placement"):
            a=make(policy,fit_reach=policy)
            self.assertTrue(a["ok"] and a["reachFit"]["applied"],a)
            info=json.loads(Path(a["report"]).read_bytes())
            stored=json.loads((self.root/policy/"contact.json").read_bytes())
            self.assertEqual(stored["actors"]["A"]["source"],"../A.hotake")
            anchor=info["actors"]["B"]["placement"]["anchor"]
            self.assertEqual(anchor,stored["actors"]["B"]["anchor"])
            stage=json.loads((self.root/policy/"stage.json").read_bytes())
            self.assertEqual(stage["actors"][1]["anchor"],anchor)
            self.assertEqual(stage["actors"][1]["duration"],2)
            self.assertEqual(stage["actors"][1]["take"],"B.hotake")
            self.assertTrue(stage["met"] and stage["contacts"][0]["met"])
            self.assertEqual(policy=="targets",anchor==self.cast["B"]["anchor"])
            b=make(policy+"-again",policy+"/contact.json")
            self.assertTrue(b["ok"])
            for actor in self.cast:
                self.assertEqual((self.root/policy/(actor+".hotake")).read_bytes(),
                                 (self.root/(policy+"-again")/(actor+".hotake")).read_bytes())
        self.assertEqual(file.read_bytes(),before)
        self.assertFalse(host.path.exists())

    def test_playback_is_measured_again(self):
        def original(who, path):
            self.assertTrue(path.is_file())
            return self.paths[who]
        r=self.run_plan([couple()],playback=original)
        self.assertTrue(r["contacts"][0]["met"])
        self.assertFalse(r["playback"]["met"])
        self.assertFalse(r["met"])

    def test_no_full_turn_at_rotational_branch_cut(self):
        a=np.broadcast_to(np.eye(3),(41,3,3))
        theta=np.deg2rad(np.linspace(167,193,len(a)))
        b=exp(np.array([0.,1.,0.])*theta[:,None])
        r=exp(rotation_step(a,b,np.linspace(0,1,len(a))))
        self.assertLess(np.max(length(log(inv(r[:-1])@r[1:]))),.105)
        np.testing.assert_allclose(r[-1],b[-1],atol=1.e-6)

    def test_touching_fade_edges_and_inclusive_last_sample(self):
        a,b=couple(),couple()
        a["span"]=[0,0,.7,1.]
        b["span"]=[1.,1.2,2.,2.]
        r=self.run_plan([a,b])
        self.assertEqual([n['holdSamples']for n in r['contacts']],[22,25])
        b["span"][0]=.8
        with self.assertRaisesRegex(ValueError,"overlaps"):
            self.run_plan([a,b],"overlap")

    def test_invalid_inputs(self):
        for i,event in enumerate([dict(couple(),span=[0,.015,.02,.4]),dict(couple(),span=[0,.5,1.,3]),
                                   dict(couple(),balance=.9),dict(couple(),bogus=0),
                                   dict(couple(),keys=[dict(at=[0,0,0],normal=[1,0,0])]),
                                   dict(couple(),keys=[dict(at=[np.inf,0,0])]),
                                   dict(couple(),project="yes"),dict(couple(),fitOpening={}),
                                   dict(couple(),separate=[False,.03,0]),dict(couple(),separate=[0,0,0]),
                                   dict(couple(),ends=[dict(end("A"),marker="Head")]),
                                   dict(couple(),weight=0)]):
            with self.subTest(i=i),self.assertRaises(ValueError):
                self.run_plan([event],str(i))
        self.paths["B"]=self.root/"bad-rate.hotake"
        fixture(self.paths["B"],fps=60)
        with self.assertRaisesRegex(ValueError,"Synchronize"):
            self.run_plan([couple()])

    def test_cli_take_only_starts_no_editor_and_refuses_overwrite(self):
        host=Host(settings())
        host.path=self.root/"private-cache"
        file=self.root/"pair.json"
        file.write_text(json.dumps({"version":1,"actors":self.cast,"contacts":[couple()]}),encoding="utf-8")
        args=vars(parser().parse_args(["contact","pair.json","--strict","--out","new"]))
        args.pop("config",None)
        with patch.object(host,"call",side_effect=AssertionError("unexpected editor startup")):
            result=perform(host,args,self.root)
            self.assertTrue(result["ok"] and result["met"],result)
            before=(self.root/"new/A.hotake").read_bytes()
            self.assertFalse(perform(host,args,self.root)["ok"])
            self.assertEqual(before,(self.root/"new/A.hotake").read_bytes())
            self.assertFalse(host.path.exists())
            self.cast["B"]["anchor"][0]=4.
            file.write_text(json.dumps({"version":1,"actors":self.cast,"contacts":[couple()]}),encoding="utf-8")
            failed=perform(host,dict(args,out="failed"),self.root)
            self.assertFalse(failed["ok"])
            self.assertTrue(Path(failed["report"]).is_file())

    def test_cli_export_failure_leaves_no_half_pack(self):
        host=Host(settings())
        bad=self.root/"bad.json"
        bad.write_text(json.dumps(dict(version=1,actors=self.cast,contacts=[couple()])),encoding="utf-8")
        with patch("ho_motion.run_blender",side_effect=RuntimeError("conversion failed")):
            r=perform(host,dict(action="contact",plan=str(bad),out="new",fbx=True),self.root)
        self.assertFalse(r["ok"])
        self.assertIn("conversion failed",r["error"])
        self.assertFalse((self.root/"new").exists())

    def test_monotonic_reach_projection(self):
        rng=np.random.default_rng(8)
        x=rng.normal(size=(100,3))
        a=np.zeros_like(x)
        b=rng.normal(size=x.shape)*.15
        radius=np.full(len(x),.5)
        z=meet(x,a,b,radius,radius)
        self.assertLess(length(z-a).max(),.50001)
        self.assertLess(length(z-b).max(),.50001)
        np.testing.assert_allclose(meet(z,a,b,radius,radius),z,atol=1.e-6)


if __name__=="__main__":
    unittest.main()
