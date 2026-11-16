"""Prepare exact Endministrator material contracts and identity texture requests.

The source is the complete eight-root Endministrator PPtr closure. No captured
Seraph material/program identity is substituted. Runtime globals use explicit
preview defaults; material availability does not certify geometry or rendering.
"""
from __future__ import annotations
import argparse
from collections import Counter
import hashlib
import json
import math
from pathlib import Path
import re

BUILD = "20261016_66da2b09"
SHADER = "HGRP/Effect/VFXBaseV2"
SHADER_ID = "CAB-9fe1ba4f3ce8edb2f54eb3e35709a336:-1430105248647086886"
PARAMETERS = {2149:698,2152:701,2155:704,2162:711,2167:716,2179:728,2182:731,2186:735,2202:751,2296:832,2302:838,2323:859}
SAMPLES = {2149:0,2152:1,2155:2,2162:4,2167:0,2179:1,2182:2,2186:4,2202:3,2296:0,2302:2,2323:1}
POLAR = {2179,2182,2186,2323}
SOFT = {2296,2302,2323}
TOPOLOGY = {2149:"",2152:"SAMPLE0",2155:"SAMPLE01",2162:"SAMPLE0123",2167:"",2179:"POLAR0",2182:"POLAR01",2186:"POLAR0123",2202:"SAMPLE012",2296:"",2302:"SAMPLE01",2323:"POLAR0"}
IDENTITY = re.compile(r"^CAB-[0-9a-f]{32}:-?[0-9]+$")

def read(path): return json.loads(path.read_text(encoding="utf-8-sig"))
def sha(data): return hashlib.sha256(data).hexdigest().upper()
def encoded(value): return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False)+"\n").encode("utf-8")
def linear(v): return v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4 if v < 1 else v**2.2
def local_keywords(keywords):
    return sorted(k for k in keywords if not k.startswith(("HG_","SRP_","DEBUG_","STEREO_","UNITY_","TEXTURE_STREAMING_")))
def active_slots(native): return ["_MainTex"]+["_SampleTex"+str(i) for i in range(SAMPLES[native])]+(["_OffsetTex"] if native==2202 else [])
def local_port_keywords(native):
    keys = [TOPOLOGY[native]] if TOPOLOGY[native] else []
    if native in SOFT: keys += ["SOFT"]
    if native == 2167: keys += ["FRESNEL"]
    if native == 2202: keys += ["VERTEX_OFFSET"]
    return ["_ENDFIELD_EFFECT_"+k for k in keys]

def gate_rules(native):
    equal = {"_SurfaceType":1,"_UseNearCameraFade":0,"_SyncDisturbWithInkWash":0,"_OnlyShowAfterInkWash":0,
      "_PaintOnVFX":0,"_IsSceneEffect":0,"_EnableHoudiniVAT":0,"_SrcBlend":1,"_DstBlend":10,
      "_AlphaSrcBlend":1,"_AlphaDstBlend":10,"_ZWrite":0,"_StencilComp":8,"_StencilOp":0}
    ranges = {"_BlendMode":(0,1),"_RenderTransparentAfterDOF":(0,1),"_ZTest":(1,8),"_CullMode":(0,2)}
    if native in POLAR: equal["_UseScreenUV"]=0; ranges["_UsePolarUV"]=(0,1)
    if native in SOFT: ranges["_SoftDistance"]=(.000001,1000000)
    if native == 2202: ranges["_OffsetSwitchDir"]=(0,2)
    return [(n,"equal",v,v) for n,v in equal.items()]+[(n,"range",*v) for n,v in ranges.items()]

def load_audit(path):
    audit=read(path)
    if audit.get("schema")!="endfield-endminf-exact-material-shader-audit-v1" or len(audit["roots"])!=8 or len(audit["materials"])!=68:
        raise ValueError("Require the complete exact eight-root / 68-material source audit.")
    evidence=Path(audit["sourceEvidence"])
    if sha(evidence.read_bytes()).lower()!=audit["sourceSHA256"].lower(): raise ValueError("Source PPtr evidence changed.")
    if any(d.get("returnCode") or d.get("unresolved") or d.get("symbolError") for d in audit["decompiled"]):
        raise ValueError("Shader reflection/decompilation has unresolved evidence.")
    return audit,read(evidence)

def variant(material,audit):
    if material["shader"]["name"]!=SHADER:return None
    if material["shader"]["key"]!=SHADER_ID:raise ValueError("VFX source shader identity mismatch.")
    candidates=[c for c in material["candidates"] if c["nativeEntry"] in PARAMETERS]
    if len(candidates)!=1:raise ValueError("No unique audited exact material-local source variant: "+material["identity"])
    c=candidates[0];n=c["nativeEntry"]
    if c["parameterEntry"]!=PARAMETERS[n] or local_keywords(c["keywords"])!=material["keywords"]:
        raise ValueError("Exact parameter/native/local-keyword association changed.")
    return c

def request(audit,evidence):
    textures={}
    for m in audit["materials"]:
        c=variant(m,audit)
        if c is None:continue
        for slot in active_slots(c["nativeEntry"]):
            t=next((t for t in m["textures"] if t["slot"]==slot),None)
            if t:
                i=t["identity"]
                if not IDENTITY.fullmatch(i["key"]):raise ValueError("Invalid exact Texture2D identity.")
                textures[i["key"]]={"identity":i["key"],"cab":i["cab"],"pathId":str(i["pathId"]),"name":i["name"]}
    return {"schema":"endfield-exact-texture-request-v1","sourceBuild":BUILD,"bundles":evidence["bundles"],"textures":sorted(textures.values(),key=lambda x:x["identity"])}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("mode",choices=["request","prepare"])
    p.add_argument("--audit",type=Path,required=True)
    p.add_argument("--payloads",type=Path)
    p.add_argument("--output",type=Path,required=True)
    a=p.parse_args();audit,evidence=load_audit(a.audit)
    if a.mode=="request":
        data=encoded(request(audit,evidence));a.output.parent.mkdir(parents=True,exist_ok=True)
        if a.output.exists() and a.output.read_bytes()!=data:raise FileExistsError("Preserve differing texture request: "+str(a.output))
        a.output.write_bytes(data);print(json.dumps({"textures":len(read(a.output)["textures"]),"request":str(a.output)}));return
    if a.payloads is None:p.error("prepare requires --payloads exact-texture-payloads.json")
    repo=Path(__file__).resolve().parents[2]
    allowed=(repo/"Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Endministrator/Effects").resolve()
    for parent in [a.output,*a.output.parents]:
        if parent.exists() and (parent.is_symlink() or getattr(parent,"is_junction",lambda:False)()):p.error("Refuse linked output ancestor.")
    output=a.output.resolve()
    if output==allowed or not output.is_relative_to(allowed):p.error("Require a subdirectory in the sole ignored Endministrator Effects project directory.")
    payload=read(a.payloads)
    if payload.get("schema")!="endfield-exact-texture-payloads-v1" or payload.get("sourceBuild")!=BUILD or payload.get("failures"):
        raise ValueError("Require passing exact-identity authored GPU texture export.")
    expected=request(audit,evidence);expected_ids={x["identity"] for x in expected["textures"]}
    exported={t["identity"]:t for t in payload["textures"] if t["status"]=="exported"}
    if set(exported)!=expected_ids or len(exported)!=payload["exported"]:raise ValueError("Texture payload identities differ from the exact physically consumed source slots.")
    files={};textures=[];programs=[];materials=[];physical=[];proofs={}
    def proof(path):
        path=path.resolve();proofs[str(path)]={"path":str(path),"sha256":sha(path.read_bytes())}
    for path in [a.audit,a.payloads,Path(audit["sourceEvidence"]),Path(__file__),Path(__file__).with_name("EndfieldExactTextureExporter")/"Program.cs"]:proof(path)
    for b in evidence["bundles"]:
        path=Path(b["path"])
        if sha(path.read_bytes()).lower()!=b["sha256"].lower():raise ValueError("Source bundle hash changed.")
    for t in exported.values():
        if t["identity"]!=t["sourceCab"]+":"+str(t["sourcePathId"]) or not t["headerExactObjectConsumption"] or t["format"]!="BC7" or t["formatId"]!=25:
            raise ValueError("Texture identity/header/format is outside the verified source contract.")
        raw=(a.payloads.parent/t["relativePath"]).read_bytes()
        if len(raw)!=t["bytes"] or sha(raw)!=t["sha256"]:raise ValueError("Original GPU texture payload changed.")
        offset=0
        for level,mip in enumerate(t["mips"]):
            w,h=max(1,t["width"]>>level),max(1,t["height"]>>level);size=max(1,(w+3)//4)*max(1,(h+3)//4)*16
            if (mip["level"],mip["width"],mip["height"],mip["offset"],mip["bytes"])!=(level,w,h,offset,size) or sha(raw[offset:offset+size])!=mip["sha256"]:
                raise ValueError("Authored GPU mip layout/hash changed.")
            offset+=size
        if offset!=len(raw) or len(t["mips"])!=t["mipCount"]:raise ValueError("Incomplete authored mip chain.")
        relative="RawTextures/"+sha(t["identity"].encode())[:24].lower()+".bytes";files[relative]=raw
        textures.append({k:v for k,v in t.items() if k not in ["status","header","sourceBundle"]}|{"relativePath":relative})
    for n,param in PARAMETERS.items():
        l=next(x for x in audit["links"] if x["shader"]==SHADER and x["nativeEntry"]==n and x["parameterEntry"]==param)
        pair={}
        for stage in ["pixel","vertex"]:
            r=next(x for x in audit["decompiled"] if x["shader"]==SHADER and x["nativeEntry"]==n and x["stage"]==stage)
            path=Path(r["source"])
            if sha(path.read_bytes())!=r["sourceSHA256"]:raise ValueError("Exact original program bytes changed.")
            proof(path);pair[stage]={"path":str(path.resolve()),"sha256":r["sourceSHA256"]}
        pp=Path(l["parameterPath"])
        if sha(pp.read_bytes()).lower()!=l["parameterSHA256"].lower():raise ValueError("Exact parameter table changed.")
        proof(pp)
        programs.append({"nativeEntry":n,"parameterEntry":param,"passName":"ForwardOnly","pair":pair,"parameterPath":str(pp.resolve()),
            "parameterSHA256":sha(pp.read_bytes()),"shaderIdentity":SHADER_ID,"sourceKeywords":local_keywords(l["native"]["keywords"]),"localKeywords":local_port_keywords(n),
            "association":"Exact serialized metadata slot/row, native entry and parameter table. Runtime global keyword selection is not claimed."})
    props={s["identity"]["name"]:{p["m_Name"]:p for p in s["propertyDefaults"]["m_Props"]} for s in audit["shaderSources"]}
    for s in audit["shaderSources"]:proof(Path(s["metadata"]))
    for m in audit["materials"]:
        tree=Path(m["sourceTree"]);proof(tree);body=read(tree)
        f={x["Key"]:x["Value"] for x in body["m_SavedProperties"]["m_Floats"]}
        if f!=m["floats"] or m["name"]!=body["m_Name"]:raise ValueError("Exact serialized material audit no longer matches its source body.")
        for x in f.values():
            if not isinstance(x,(int,float)) or not math.isfinite(x):raise ValueError("Nonfinite source scalar.")
        vectors=[]
        for name,color in m["colors"].items():
            if name not in props[m["shader"]["name"]]:continue
            value=[color[k] for k in "rgba"]
            if not all(math.isfinite(x) for x in value):raise ValueError("Nonfinite source vector.")
            is_color=props[m["shader"]["name"]][name]["m_Type"]==0
            vectors.append({"name":name,"value":[linear(x) for x in value[:3]]+[value[3]] if is_color else value,"sourceGammaValue":value if is_color else []})
        envs={x["Key"]:x["Value"] for x in body["m_SavedProperties"]["m_TexEnvs"]}
        for name,env in envs.items():vectors.append({"name":name+"_ST","value":[env["m_Scale"]["x"],env["m_Scale"]["y"],env["m_Offset"]["x"],env["m_Offset"]["y"]]})
        c=variant(m,audit);n=c["nativeEntry"] if c else -1;reasons=[];gates=[];bindings=[]
        if c is None:
            reasons=["Original "+m["shader"]["name"]+" "+("HGBuffer/parallax/emissive/VAT" if m["shader"]["name"]=="HGRP/LitEffect" else "Refraction/screen-color offset")+" pass is not ported; no substitute material is created."]
        else:
            for name,mode,minimum,maximum in gate_rules(n):
                value=f.get(name)
                if value is None:raise ValueError("A canonical source gate is not serialized: "+name)
                gates.append({"name":name,"value":value,"mode":mode,"minimum":minimum,"maximum":maximum})
                if not minimum<=value<=maximum:reasons.append(f"Unsupported active source contract: {name}={value}")
            for slot in active_slots(n):
                env=envs[slot];t=next((t for t in m["textures"] if t["slot"]==slot),None)
                if env["m_Texture"]["m_PathID"]==0:
                    if props[SHADER][slot]["m_DefTexture"]["m_DefaultName"]!="white":raise ValueError("Unverified null source texture default: "+slot)
                    binding={"name":slot,"identity":"","defaultWhite":True}
                else:
                    if t is None or t["identity"]["key"] not in exported:raise ValueError("Exact physical texture closure is incomplete.")
                    binding={"name":slot,"identity":t["identity"]["key"],"defaultWhite":False}
                bindings.append(binding);physical.append({"material":m["identity"],"materialName":m["name"],"nativeEntry":n,**binding})
        materials.append({"identity":m["identity"],"name":m["name"],"shader":m["shader"]["name"],"shaderIdentity":m["shader"]["key"],"supported":not reasons,"reasons":reasons,
            "nativeEntry":n,"parameterEntry":c["parameterEntry"] if c else -1,"renderQueue":m["queue"],"sourceKeywords":m["keywords"],"activeGates":gates,
            "floats":[{"name":k,"value":v} for k,v in f.items()],"vectors":vectors,"textures":bindings,"sourceTextureReferences":m["textures"],"uses":m["uses"]})
    manifest={"schema":"endfield-endministrator-effect-material-contracts-v1","sourceShader":SHADER,"sourceBuild":BUILD,"proofs":list(proofs.values()),"programs":programs,
      "defaultContext":{"globalMipBias":0,"exposureReciprocal":1,"vfxTime":0,"lodFade":[1000,0,0,0],"instanceColorSubtract":[0,0,0,0],"timeControls":[0,0,0,0]},
      "contextKind":"explicit-preview-defaults-not-captured","materials":materials,"textures":textures,
      "boundary":"Source exact material-local shader association, serialized values and authored GPU inputs only. No captured global keyword/constant, particle stream, geometry/skinning, attachment, timing or render-parity claim. LitEffect and Refraction remain withheld."}
    files["effect-material-contracts.json"]=encoded(manifest)
    files["physical-texture-slots.json"]=encoded(physical)
    files["material-source-summary.json"]=encoded({"schema":"endfield-endministrator-material-source-summary-v1","materials":len(materials),"supported":sum(m["supported"] for m in materials),
      "withheld":sum(not m["supported"] for m in materials),"textures":len(textures),"physicalSlots":len(physical),"families":dict(Counter(m["shader"] for m in materials)),
      "beforeDoF":sum(m["supported"] and next(v["value"] for v in m["floats"] if v["name"]=="_RenderTransparentAfterDOF")<.5 for m in materials),
      "afterDoF":sum(m["supported"] and next(v["value"] for v in m["floats"] if v["name"]=="_RenderTransparentAfterDOF")>=.5 for m in materials),"outputFiles":{k:sha(v) for k,v in files.items()}})
    for name,data in files.items():
        path=output/name
        if not path.resolve().is_relative_to(output):raise ValueError("Output escaped selected directory.")
        if path.exists() and path.read_bytes()!=data:raise FileExistsError("Preserve differing existing contract: "+str(path))
    for name,data in files.items():
        path=output/name;path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(data)
    if any((output/name).read_bytes()!=data for name,data in files.items()):raise IOError("Contract read-back mismatch.")
    print(json.dumps({"output":str(output),"materials":len(materials),"supported":sum(m["supported"] for m in materials),"textures":len(textures),"physicalSlots":len(physical),"withheldReasons":dict(Counter(r for m in materials for r in m["reasons"]))},ensure_ascii=False))

if __name__=="__main__":main()
