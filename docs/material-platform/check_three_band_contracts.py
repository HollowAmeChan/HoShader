#!/usr/bin/env python3
"""Read-only guard for the shared three-band parameter and pure-math contract."""
from pathlib import Path
import argparse
import hashlib
import importlib.util
import json
import re

HERE=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location("ho_shader_parser",HERE/"check_localization.py")
parser=importlib.util.module_from_spec(spec); spec.loader.exec_module(parser)
NATIVE_FIELDS={"_RampMap","_ShadowTint","_ShadowCurveLUT","_SkinResponseLUT"}
SOURCE_SUFFIXES={".shader",".hlsl",".cginc"}

def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def fields(source):
    clean=parser.strip_comments(source); result={}
    for row in parser.properties(clean):
        name=row["name"]
        match=re.search(r"\b"+re.escape(name)+r'\s*\(\s*"[^"]*"\s*,\s*(.*?)\)\s*=\s*([^\r\n]+)',clean,re.S)
        if not match: raise ValueError("cannot read type/default: "+name)
        typ=re.sub(r"\s+","",match[1])
        raw=match[2].strip()
        if typ in {"Color","Vector"}:
            value=[float(v.strip()) for v in raw[raw.index("(")+1:raw.index(")")].split(",")]
        elif typ in {"2D","3D","Cube","2DArray","CubeArray"}:
            value=re.search(r'"([^"]*)"',raw)[1]
        else: value=float(raw)
        if name in result: raise ValueError("duplicate property: "+name)
        result[name]={**row,"type":typ,"default":value}
    return result

def native_ui(attrs,mode):
    return any(kind=="ShowIf" and len(args)>=3 and args[0]==mode
               and args[1]=="Less" and float(args[2])==0.5 for kind,args in attrs)

def check_shader_source(source,case,contract):
    errors=[]
    try: actual=fields(source)
    except (ValueError,TypeError,IndexError) as error: return [str(error)]
    for entry in contract["properties"]:
        name=entry["name"]; row=actual.get(name)
        if row is None: errors.append("missing shared property "+name); continue
        if row["type"]!=re.sub(r"\s+","",entry["type"]): errors.append(name+": property type drift")
        if row["default"]!=entry["default"]: errors.append(name+": default drift")
    for name in actual:
        if name in contract["advancedProperties"] or any(name.startswith(p) for p in contract["retiredRuntimePrefixes"]):
            errors.append("retired shadow property "+name)
        if name in NATIVE_FIELDS:
            if name not in case.get("nativeProperties",[]): errors.append("unexpected native LUT/tint "+name)
            elif not native_ui(actual[name]["attrs"],case.get("mode")): errors.append(name+": native UI must be mode-gated")
    if not case.get("mode") and "_ShadowMode" in actual:
        errors.append("unexpected Native/ThreeBand selector")
    if case.get("mode"):
        mode=actual.get(case["mode"])
        if not mode or mode["type"]!="Float" or mode["default"]!=0: errors.append("Native/ThreeBand mode must default to Native0")
        else:
            options=[args for kind,args in mode["attrs"] if kind=="SubEnum"]
            if not any(args[1:]==["Native","0","ThreeBand","1"] for args in options):
                errors.append("Native/ThreeBand mode values drift")
    return errors

def runtime_errors(source,contract):
    clean=parser.strip_comments(source)
    names=set(re.findall(r"\b_\w+\b",clean))
    return ["retired runtime identifier "+name for name in sorted(names)
            if name in contract["advancedProperties"] or any(name.startswith(p) for p in contract["retiredRuntimePrefixes"])]

def local_graph(path,package,seen=None):
    seen=set() if seen is None else seen
    path=path.resolve()
    if not path.is_relative_to(package.resolve()): raise ValueError("include escapes material package")
    if path in seen: return ""
    seen.add(path); text=parser.strip_comments(path.read_text(encoding="utf-8-sig"))
    pieces=[text]
    for include in re.findall(r'#include(?:_with_pragmas)?\s+"([^"]+)"',text):
        if include.startswith("Packages/"): continue
        child=path.parent/include
        if child.is_file(): pieces.append(local_graph(child,package,seen))
    return "\n".join(pieces)

def function_regions(source):
    pattern=r"\b(?:void|half[234]?|float[234]?|[A-Z]\w+)\s+(\w+)\s*\([^;{}]*\)\s*(?::\s*\w+)?\s*\{"
    regions=[]
    for match in re.finditer(pattern,source):
        if match[1] in {"if","for","while","switch"}: continue
        body=parser.block(source,match.end()-1)
        regions.append((match[1],match.start(1),match.end()-1,match.end()+len(body)))
    return regions

def native_call_errors(source,names,mode="_ShadowMode",alias=None):
    """Accept native blocks, three-band early returns, or explicit native ternary arms."""
    clean=parser.strip_comments(source); regions=function_regions(clean); errors=[]
    definitions={start for _,start,_,_ in regions}
    if alias and not re.search(r"\b"+re.escape(alias)+r"\s*=\s*"+re.escape(mode)+r"\s*<=?\s*0\.5",clean):
        errors.append("native branch alias is not bound to mode0")
    for name in names:
        for call in re.finditer(r"\b"+re.escape(name)+r"\s*\(",clean):
            pos=call.start()
            if pos in definitions: continue
            enclosing=[r for r in regions if r[2]<pos<r[3]]
            if not enclosing: errors.append(name+": call outside a checked function"); continue
            region=min(enclosing,key=lambda r:r[3]-r[2]); body=clean[region[2]+1:region[3]]
            relative=pos-region[2]-1; guarded=False
            native_condition=re.escape(mode)+r"\s*<=?\s*0\.5[fh]?"
            if alias: native_condition+="|"+re.escape(alias)
            for branch in re.finditer(r"\bif\s*\(\s*("+native_condition+r")(?:\s*&&\s*_UseShadow\s*>\s*0\.5[fh]?)?\s*\)\s*\{",body):
                child=parser.block(body,branch.end()-1)
                if branch.end()<=relative<branch.end()+len(child): guarded=True
            for branch in re.finditer(r"\bif\s*\(\s*"+re.escape(mode)+r"\s*>\s*0\.5[fh]?\s*\)\s*\{",body):
                child=parser.block(body,branch.end()-1)
                if branch.end()+len(child)<relative and re.search(r"\breturn\s+[^;{}]+;\s*$",child): guarded=True
            line=body[body.rfind("\n",0,relative)+1:relative]
            if re.search(re.escape(mode)+r"\s*>\s*0\.5[fh]?\s*\?[^:]+:",line): guarded=True
            if not guarded: errors.append(name+": native LUT call is not mode-gated")
    return errors

def kernel_errors(payload,expected):
    errors=[]
    if b"\r" in payload: errors.append("kernel requires canonical LF newlines")
    if hashlib.sha256(payload).hexdigest()!=expected: errors.append("kernel copy differs from canonical bytes")
    code=parser.strip_comments(payload.decode("utf-8-sig"))
    if re.search(r"\b(?:TEXTURE2D|SAMPLER|SAMPLE_TEXTURE2D|GetMainLight|GetAdditionalLight|normalize)\s*\(",code):
        errors.append("shared kernel is no longer pure portable math")
    return errors

def library_errors(root,contract,packages):
    errors=[]
    for section in ("kernel","parameters"):
        entry=contract[section]
        try:
            authority=(root/entry["authoritativeSource"]).read_bytes()
            if b"\r" in authority: errors.append("authority: "+section+" requires canonical LF newlines")
            if section=="kernel":
                errors.extend("authority: "+e for e in kernel_errors(authority,entry["sha256"]))
            elif hashlib.sha256(authority).hexdigest()!=entry["sha256"]:
                errors.append("authority: parameter declarations differ from canonical bytes")
        except OSError as error:
            errors.append(section+": "+str(error)); authority=None
        for package in packages:
            try:
                payload=(root/package/entry["file"]).read_bytes()
                if authority is not None and payload!=authority:
                    errors.append(package+": "+section+" mirror differs from authoritative source")
                if hashlib.sha256(payload).hexdigest()!=entry["sha256"]:
                    errors.append(package+": "+section+" mirror differs from contract hash")
            except OSError as error:errors.append(package+": "+str(error))
    return errors

def check(root,contract):
    reports=[]; packages=sorted({c["package"] for c in contract["cases"]})
    errors=library_errors(root,contract,packages)
    for package in packages:
        base=root/package
        try:
            owner=read_json(base/"package.json")["name"]
            sources=list((base/"Runtime").rglob("*"))+list((base/"ShaderLibrary").rglob("*"))
            for path in sources:
                if path.suffix not in SOURCE_SUFFIXES: continue
                text=path.read_text(encoding="utf-8-sig")
                errors.extend(package+"/"+path.name+": "+e for e in runtime_errors(text,contract))
                for include in re.findall(r'#include(?:_with_pragmas)?\s+"Packages/([^/]+)/',parser.strip_comments(text)):
                    if include.startswith("com.hoshader.") and include!=owner:
                        errors.append(package+": cross-UPM include "+include)
        except (OSError,ValueError,KeyError) as error: errors.append(package+": "+str(error))
    for case in contract["cases"]:
        label=case["package"]+"/"+case["shader"]; base=root/case["package"]
        problems=[]
        try:
            problems.extend(check_shader_source((base/"Runtime/Shaders"/case["shader"]).read_text(encoding="utf-8-sig"),case,contract))
            graph=local_graph(base/"Runtime/Shaders"/case["input"],base)
            uniforms={name:kind for kind,name in re.findall(r"\b(float4|float|half4|half)\s+(_\w+)\s*;",graph)}
            for name,kind in contract["uniformTypes"].items():
                if len(re.findall(r"\b(?:float4|float|half4|half)\s+"+re.escape(name)+r"\s*;",graph))!=1:
                    problems.append(name+": common uniform must be declared once")
                if uniforms.get(name)!=kind: problems.append(name+": common uniform missing or type drift")
            for name in contract["textures"]:
                texture=r"\b(?:TEXTURE2D|UNITY_DECLARE_TEX2D_NOSAMPLER)\s*\(\s*"+re.escape(name)+r"\s*\)"
                texture+=r"|\b(?:Texture2D|sampler2D)\s+"+re.escape(name)+r"\s*;"
                if not re.search(texture,graph): problems.append(name+": shared texture declaration missing")
            route=case.get("nativeCalls")
            if route:
                text=(base/"Runtime/Shaders"/route["file"]).read_text(encoding="utf-8-sig")
                problems.extend(native_call_errors(text,route["functions"],case["mode"],route.get("alias")))
        except (OSError,ValueError,KeyError,TypeError) as error: problems.append(str(error))
        reports.append({"shader":label,"passed":not problems,"errors":problems})
        errors.extend(label+": "+e for e in problems)
    return {"passed":not errors,"packages":len(packages),"materialShaders":len(reports),
            "sharedProperties":len(contract["properties"]),"sharedUniforms":len(contract["uniformTypes"]),
            "sharedTextures":len(contract["textures"]),"errors":errors,"cases":reports}

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--root",type=Path,default=HERE.parents[1])
    cli.add_argument("--contract",type=Path,default=HERE/"shadow-response-contract.json")
    args=cli.parse_args(); report=check(args.root,read_json(args.contract))
    print(json.dumps(report,ensure_ascii=False,indent=2)); return 0 if report["passed"] else 1
if __name__=="__main__": raise SystemExit(main())
