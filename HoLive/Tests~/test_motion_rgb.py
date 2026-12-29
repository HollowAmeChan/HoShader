"""Offline fixtures for the RGB MoCap v1 receipt and face TXT adapter."""
import argparse
from contextlib import redirect_stdout
from fractions import Fraction
import hashlib
import io
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/".agents/skills/ho-live-motion/scripts"))
import motion_rgb as rgb


class RgbTiming(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.out = Path(tmp.name)
        self.args = argparse.Namespace(inspect=self.out/"project.json", contacts=self.out/"contacts.json",
            actor="slot 2", take="single", person_id=1, support=self.out/"support.json",
            take_sha256="a"*64,origin="1/30")
        self.project = dict(ok=True,schema_version=1,model="flowhmr",people=[dict(id=1,name="A")],takes=[
            dict(id="single",project="C:/demo/A",person_id=1,person="A",frames=7,result="refined",export_ready=True)])
        self.doc = dict(ok=True,schema_version=1,project="c:\\demo\\A",fps=30,frames=7,warning=None,
            ranges=[None,[]],revision="r1",automatic=[[[0,2],[4,7]],[[2,5]],None,[[5,6]]],
            stay_in_place=None,hand_floor_guard=[])
        self.scan = dict(action="support",version=1,calibrated=True,takeSha256="a"*64,samples=12,fps=60,
            windows=[dict(side="Left",first=0,stop=5,mode="pivot"),dict(side="Right",first=3,stop=9,mode="plant")])

    def run_case(self):
        for path,doc in ((self.args.inspect,self.project),(self.args.contacts,self.doc),(self.args.support,self.scan)):
            path.write_text(json.dumps(doc), encoding="utf-8")
        return rgb.contacts(self.args)

    def test_manual_empty_does_not_restore_auto(self):
        res=self.run_case()
        self.assertEqual(res["tracks"]["RightFoot"]["source"],"manual")
        self.assertEqual(res["tracks"]["RightFoot"]["automatic"],[[2,5]])
        self.assertEqual(res["support"]["candidateIntervals"],dict(
            LeftFoot=[[0,2],[6,12]], RightFoot=[], LeftHand=None, RightHand=[[8,10]]))
        self.assertEqual([c["rgbSamples"] for c in res["support"]["comparisons"]],[2,0])
        self.assertEqual(res["support"]["differences"]["Left"],
                         dict(commonSamples=2,hoOnly=[[2,5]],rgbOnly=[[6,12]],onReview=[],outsideHo=[[6,12]]))
        self.assertEqual(res["support"]["differences"]["Right"]["hoOnly"],[[3,9]])
        self.assertIsNone(res["optionWindows"]["stay_in_place"])
        self.assertEqual(res["optionWindows"]["hand_floor_guard"],[])
        self.assertFalse(res["solverReappliedVerified"] or res["finalCastVerified"])

    def test_no_track_is_unknown(self):
        self.doc.update(automatic=None,ranges=None)
        self.assertIsNone(self.run_case()["support"]["comparisons"][0]["rgbSamples"])

    def test_one_reviewed_window(self):
        motion=self.out/'a.hotake'
        profile=self.out/'feet.json'
        plan=self.out/'contacts.review.json'
        motion.write_bytes(b"sample")
        profile.write_text('{"feet":{},"ground":0}',encoding='utf-8')
        self.scan["profileSha256"]=hashlib.sha256(profile.read_bytes()).hexdigest()
        self.scan["takeSha256"]=self.args.take_sha256=hashlib.sha256(motion.read_bytes()).hexdigest()
        self.scan["windows"].append(dict(side="Left",mode="review",first=6,stop=11,pivot=.8))
        self.args.actor='lead'
        result=self.run_case()
        self.assertEqual(result['support']['differences']['Left']['onReview'],[[6,11]])
        self.assertEqual(result['support']['differences']['Left']['outsideHo'],[[11,12]])
        plan.write_text(json.dumps(result),encoding='utf-8')
        a=argparse.Namespace(review=plan,scan=self.args.support,shoes=profile,motion=motion,side="Left",
                             actor='lead',frames=[6,11],ease=1,knee=5,step=1.7,mode="pivot")
        proposal=rgb.trial(a)['actors']['lead']['support']
        self.assertEqual(proposal["windows"][0],dict(side='Left',span=[6/60,7/60,9/60,10/60],mode="pivot",pivot=.8))
        self.assertNotIn("floorGuard",proposal)
        a.protect=[[0,6],[11,12]]
        self.assertEqual(rgb.trial(a)['actors']['lead']['support'],proposal)
        for change in ({"mode":"plant"},{"actor":"other"},{"frames":[5,11]},{"frames":[6,12]},
                       {"knee":float("nan")},{"ease":3},{"protect":[[4,7]]},
                       {"protect":[[0,6],[10,11]]},{"protect":[[8,9]]},{"protect":[[11,13]]}):
            with self.subTest(change=change), self.assertRaises(ValueError):
                rgb.trial(argparse.Namespace(**(vars(a)|change)))
        motion.write_bytes(b"changed")
        with self.assertRaises(ValueError):
            rgb.trial(a)

    def test_half_open(self):
        for rate in (Fraction(60000,1001),Fraction("59.94")):
            self.assertEqual(rgb.project_windows([[2,5],[5,9]],rate,rate/2,Fraction(1,rate),8),[[1,2],[2,4]])

    def test_wrong_identity_and_stale(self):
        for key,bad in (("warning","stale"),("frames",99),("frames",True),("project","D:/demo/A"),
                        ("ranges",[[[1,7],[2,6]],[]]),("automatic",[[[-1,2]],[]]),("fps",0)):
            old=self.doc[key]
            self.doc[key]=bad
            with self.subTest(key=key), self.assertRaises(ValueError):
                self.run_case()
            self.doc[key]=old
        self.args.person_id=2
        with self.assertRaises(ValueError):
            self.run_case()

    def test_duplicate_take(self):
        self.project["takes"].append(dict(self.project["takes"][0],id="again"))
        with self.assertRaises(ValueError):
            self.run_case()

    def test_hash_and_clock(self):
        self.scan["takeSha256"]="b"*64
        with self.assertRaises(ValueError):
            self.run_case()
        self.args.take_sha256="b"*64
        self.args.origin="2/30"
        with self.assertRaises(ValueError):
            self.run_case()

    def test_write_once_and_duplicate_json(self):
        self.run_case()
        output=self.out/"review.json"
        cmd=["contacts",str(self.args.inspect),str(self.args.contacts),"--person-id","1","--take","single",
             "--actor","slot 2","--out",str(output)]
        with redirect_stdout(io.StringIO()):
            self.assertEqual(rgb.main(cmd),0)
            sealed=output.read_bytes()
            self.assertEqual(rgb.main(cmd),1)
            self.assertEqual(output.read_bytes(),sealed)
        self.args.inspect.write_text('{"ok":true,"ok":true}',encoding="utf-8")
        with self.assertRaises(ValueError):
            rgb.receipt(self.args.inspect)


def fixture():
    keys=sorted(rgb.FACE)
    columns="export_frame export_seconds source_frame source_seconds state last_detected_source_frame".split()+keys
    rows=["# rgbmocap_face_v1","# channels=ARKit52; tongueOut=unsupported_zero",
          "# frame_origin=0; timestamps=seconds; missing_values=empty",
          "# state=tracked,held,missing,reference",'# person="A"',
          "# fps=30.000000000; capture_fps=30; capture_start=0.033333333","\t".join(columns)]
    for frame,state,source,found in ((0,"reference","",""),(1,"missing","-1",""),(2,"tracked","0","0"),(3,"held","1","0")):
        weights=["" if state=="missing" else "0.25" if state!="reference" and k=="jawOpen" else "0" for k in keys]
        rows.append("\t".join([str(frame),f"{frame/30:.9f}",source,
                              f"{(frame-1)/30:.9f}" if frame else "",state,found]+weights))
    return "\n".join(rows)


class RgbFace(unittest.TestCase):
    def test_reference_and_negative_missing(self):
        hz,rows,capture=rgb.face_rows(fixture(),"A")
        self.assertEqual((hz,capture["fps"]),(30,30))
        self.assertEqual([r["state"] for r in rows],["missing","tracked","held"])
        self.assertEqual([r["tracked"] for r in rows],[False,True,False])
        self.assertEqual(rows[2]["weights"]["jawOpen"],.25)
        self.assertEqual(rows[0]["source_frame"],-1)
        self.assertNotIn("tongueOut",rows[1]["weights"])

    def test_bad_take_clock_state_signal(self):
        for old,new in (('"A"','"B"'),("0.25","NaN"),("0.033333333\t-1","1\t-1"),("held\t0","held\t1"),
                        ("tongueOut","jawOpen"),("0.100000000\t1","1\t1"),("capture_fps=30","capture_fps=90")):
            self.assertIn(old,fixture())
            with self.subTest(old=old),self.assertRaises(ValueError):
                rgb.face_rows(fixture().replace(old,new),"A")
        with self.assertRaises(ValueError):
            rgb.face_rows(fixture()[:-1]+"1","A")


if __name__=="__main__":
    unittest.main()
