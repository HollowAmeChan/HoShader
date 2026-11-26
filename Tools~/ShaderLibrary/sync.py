#!/usr/bin/env python3
"""Synchronize only registered HoShader function-library mirrors; default is read-only."""
from pathlib import Path,PurePosixPath
import argparse
import json
import re
import uuid

HERE=Path(__file__).resolve().parent
EXTENSIONS={".hlsl",".hlsli",".cginc"}

def scoped(root,value,prefix=None):
    if not isinstance(value,str) or "\\" in value or ":" in value:
        raise ValueError("invalid relative path: "+repr(value))
    rel=PurePosixPath(value)
    if rel.is_absolute() or not rel.parts or any(p in {"",".",".."} for p in value.split("/")):
        raise ValueError("unsafe relative path: "+value)
    if prefix and rel.parts[0]!=prefix: raise ValueError("path must be under "+prefix+": "+value)
    target=root.joinpath(*rel.parts)
    if not target.resolve().is_relative_to(root.resolve()): raise ValueError("path escapes repository: "+value)
    return target

def read_manifest(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def plan(root,manifest):
    if manifest.get("schema")!=1: raise ValueError("unsupported manifest schema")
    packages=manifest.get("packages",{})
    actions=[]; ids=set(); destinations=set(); guids=set()
    for entry in manifest.get("entries",[]):
        identity=entry.get("id")
        if not identity or identity in ids: raise ValueError("duplicate or absent entry id")
        ids.add(identity)
        if entry.get("policy")!="byte-identical": raise ValueError("unapproved mirror policy: "+identity)
        source=scoped(root,entry["source"],"ShaderLibrary~")
        if source.suffix not in EXTENSIONS or not source.is_file(): raise ValueError("missing shader-library authority: "+str(source))
        data=source.read_bytes()
        if b"\r" in data: raise ValueError("authority must use canonical LF newlines: "+str(source))
        if not entry.get("mirrors"): raise ValueError("mirror list is empty: "+identity)
        for mirror in entry["mirrors"]:
            package=mirror["package"]
            if package not in packages or not re.fullmatch(r"[A-Za-z0-9_-]+",package): raise ValueError("unknown package: "+package)
            base=scoped(root,package)
            package_json=base/"package.json"
            if not package_json.is_file() or read_manifest(package_json).get("name")!=packages[package]:
                raise ValueError("package identity drift: "+package)
            relative=mirror["path"]; scoped(base,relative,"ShaderLibrary")
            target=scoped(root,package+"/"+relative)
            if target.suffix not in EXTENSIONS or target==source: raise ValueError("invalid shader mirror: "+str(target))
            key=str(target.resolve()).casefold()
            if key in destinations: raise ValueError("duplicate mirror target: "+str(target))
            destinations.add(key)
            guid=mirror.get("guid","")
            if not re.fullmatch(r"[0-9a-f]{32}",guid): raise ValueError("registered mirror GUID required: "+str(target))
            if guid in guids: raise ValueError("duplicate mirror GUID: "+guid)
            guids.add(guid)
            meta=scoped(base,relative+".meta","ShaderLibrary")
            parent=target.parent
            while parent!=base:
                scoped(base,parent.relative_to(base).as_posix()+".meta")
                parent=parent.parent
            if meta.exists():
                found=re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$",meta.read_text(encoding="utf-8-sig"))
                if not found or found[1]!=guid: raise ValueError("mirror GUID drift; restore metadata: "+str(meta))
            actions.append({"id":identity,"source":source,"target":target,"data":data,"guid":guid,"package":package,"relative":relative})
    if not actions: raise ValueError("manifest contains no mirrors")
    # Ownership records are deliberately non-executable: no source or target is resolved or written.
    for record in manifest.get("ownershipRecords",[]):
        if record.get("automaticSync") is not False: raise ValueError("ownership records must never enable automatic sync")
    return actions

def create_parent_metadata(root,action):
    package=root/action["package"]
    parent=action["target"].parent
    chain=[]
    while parent!=package:
        if not parent.resolve().is_relative_to(package.resolve()): raise ValueError("mirror parent escaped package")
        chain.append(parent);parent=parent.parent
    for directory in reversed(chain):
        directory.mkdir(exist_ok=True)
        meta=Path(str(directory)+".meta")
        if not meta.exists():
            relative=directory.relative_to(root).as_posix()
            guid=uuid.uuid5(uuid.NAMESPACE_URL,"hoshader-library-folder:"+relative).hex
            meta.write_text("fileFormatVersion: 2\nguid: "+guid+"\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n",encoding="utf-8",newline="\n")

def synchronize(root,manifest,write=False):
    actions=plan(root,manifest)  # Validate every path/GUID before making any change.
    drift=[];written=[]
    for action in actions:
        target=action["target"];meta=Path(str(target)+".meta")
        differs=not target.is_file() or target.read_bytes()!=action["data"]
        missing_meta=not meta.exists()
        if differs or missing_meta:
            drift.append(target.relative_to(root).as_posix())
            if write:
                create_parent_metadata(root,action)
                if differs: target.write_bytes(action["data"])
                if missing_meta: meta.write_text("fileFormatVersion: 2\nguid: "+action["guid"]+"\n",encoding="utf-8",newline="\n")
                written.append(target.relative_to(root).as_posix())
    return {"passed":write or not drift,"mode":"write" if write else "check","entries":len(manifest["entries"]),
            "mirrors":len(actions),"drift":drift,"written":written,"ownershipRecords":len(manifest.get("ownershipRecords",[]))}

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    operation=cli.add_mutually_exclusive_group()
    operation.add_argument("--check",action="store_true")
    operation.add_argument("--write",action="store_true")
    cli.add_argument("--root",type=Path,default=HERE.parents[1])
    cli.add_argument("--manifest",type=Path,default=HERE/"manifest.json")
    args=cli.parse_args()
    try: result=synchronize(args.root,read_manifest(args.manifest),args.write)
    except (ValueError,OSError,KeyError,TypeError) as error:
        result={"passed":False,"error":str(error)}
    print(json.dumps(result,ensure_ascii=False,indent=2))
    return 0 if result["passed"] else 1
if __name__=="__main__": raise SystemExit(main())
