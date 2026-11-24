"""Derive a tests-only tap observer from the exact current Runtime Spot module, without changing its arithmetic."""
from pathlib import Path
import hashlib
import re

ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'ZMD_URP/Runtime/Shaders/EndfieldOutlineSpot.hlsl'
OUTPUT=ROOT/'ZMD_viewer/Tests~/Editor/EndfieldOutlineSpotInstrumented.hlsl'
COMPARE='    uint probeIndex=_ProbeSpotCursor++;\n    if(probeIndex<9u)_ProbeSpotTaps[probeIndex]=float4(uv,depth,1);\n'
FILTERED='\n    _ProbeSpotFiltered=filtered;'
STRENGTH='\n    _ProbeSpotStrength=strength;'


def run():
    original=SOURCE.read_text(encoding='utf-8-sig');result=original
    anchor='    return _EndfieldOutlineSpotDepthAtlas.SampleCmpLevelZero(sampler_LinearClampCompare,uv,depth);'
    assert result.count(anchor)==1
    result=result.replace(anchor,COMPARE+anchor)
    result,count=re.subn(r'(    precise float filtered=mad\(.*?\);)',lambda m:m[1]+FILTERED,result,count=1,flags=re.S)
    assert count==1
    anchor='    precise float strength=min((fade*fade)*mad(fade,-2,3),biasFade.w);'
    assert result.count(anchor)==1;result=result.replace(anchor,anchor+STRENGTH)
    assert result.replace(COMPARE,'').replace(FILTERED,'').replace(STRENGTH,'')==original
    prefix='// Generated observer of Runtime EndfieldOutlineSpot.hlsl; no arithmetic edit.\n// RuntimeSHA256:'+hashlib.sha256(SOURCE.read_bytes()).hexdigest()+'\n'
    OUTPUT.write_text(prefix+result,encoding='utf-8',newline='\n')
    print('Prepared '+str(OUTPUT))


if __name__=='__main__':run()
