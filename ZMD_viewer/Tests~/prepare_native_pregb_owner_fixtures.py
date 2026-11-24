#!/usr/bin/env python3
"""Promote bounded original PreGB o2 encoder results to small GPU fixtures.

Reads the independent source audit, rechecks source DXBC/physical owner words,
and writes TestResults only. No Unity/GPU/extraction/production asset changes.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import struct

from ardelia_captured_lighting_audit import need,proof
from ardelia_role_receiver_source_audit import encode_owner
from outline_material_inputs_audit import PROJECT,read

SOURCE=PROJECT/"TestResults/ArdeliaFurSource/RoleReceiver/role-receiver-source-audit.json"
OUTPUT=SOURCE.parent/"native-owner-original-fixtures.json"

def checked(p):
    path=Path(p["path"]);need(path.is_file() and path.stat().st_size==p["bytes"] and hashlib.sha256(path.read_bytes()).hexdigest()==p["sha256"],"Source proof changed: "+str(path));return path

def run():
    source=read(SOURCE);need(source["schema"]=="endfield-ardelia-role-receiver-source-v1" and source["passed"],"Regenerate original owner source audit")
    checked(source["producer"]);owner=source["owner"];programs=owner["selectedPixelPrograms"];rows=[]
    by_event={e:p for p in programs for e in p["events"]}
    for p in programs:checked(p["pixelProgram"]["source"])
    def row(label,event,p,encoded,kind):
        fresh=encode_owner(p["ownerEncodingInstructions"],encoded["word"],p["sourceCBSlot"])
        need(fresh==encoded,"Re-executed original encoder differs from frozen source audit")
        return dict(name=label,kind=kind,event=event,sourcePS=p["pixelProgram"]["runtimeHash"],word=fresh["word"],
            expectedRGBA=fresh["sourceFloatRGBA"],expectedLoadedRGBA=fresh["normalizedLoadedRGBA"],expectedCodes=fresh["typedR10G10B10A2"],expectedRawHex=fresh["packedLittleEndian"])
    windows=[]
    for binding in owner["sourceEncodedPerDraw"]:
        cb=binding["sourcePerDrawCB"];path=checked(cb["pool"])
        with path.open("rb") as stream:stream.seek(cb["offsetBytes"]);raw=stream.read(cb["lengthBytes"])
        need(hashlib.sha256(raw).hexdigest()==cb["windowSHA256"] and struct.unpack_from("<I",raw,88)[0]==258,"Source physical owner word changed")
        windows.append(cb)
        rows.append(row("source-event"+str(binding["event"]),binding["event"],by_event[binding["event"]],binding["encoding"],"actual-source-owner"))
    for p in programs:
        for c in p["controlledAllChannelEncodes"]:
            rows.append(row("original-"+p["pixelProgram"]["runtimeHash"]+"-word"+c["hex"],-1,p,c,"original-instruction-all-channel-control"))
    need(sum(x["kind"]=="actual-source-owner" for x in rows)==10 and len(programs)==6 and len(rows)==52,"Source fixture coverage changed")
    return dict(schema="endfield-native-pregb-owner-original-v1",passed=True,producer=proof(Path(__file__)),sourceAudit=proof(SOURCE),
        scope="Original o2 encoder instruction results re-executed independently for ten physical Ardelia owner258 draws and seven all-channel words on each of six selected original PS programs. Expected raw bytes refer to R10G10B10A2 UNorm typed storage; original source game owner pixels were not exported. Current production function/actual fourth-MRT store/load require separate sole-project GPU execution.",
        sourcePrograms=[p["pixelProgram"] for p in programs],physicalOwnerWindows=windows,fixtures=rows,
        descriptor=dict(unityFormat="A2B10G10R10_UNormPack32",sourceFormat="R10G10B10A2_UNORM",width=1,height=1,mips=1,samples=1,
            rawBytesPerPixel=4,channels="R0..9/G10..19/B20..29/A30..31 little endian",encodingLiteralRGB="0x3a802008",encodingLiteralAlpha="0x3eaaaaab"),
        requiredProductionABI=dict(module="EndfieldNativePreGBOwner.hlsl",function="float4 EndfieldNativePreGBOwnerEncode(uint packed)",
            uniform="uint _EndfieldNativePreGBOwnerPacked",transport="CommandBuffer.SetGlobalInteger(unchecked((int)word)); no Color/float reinterpretation",ownerMRTSlot=3,
            matrixProbeUAVSlot=4,scope="Actual PreGB fourth-MRT check must wait until Runtime caller and diagnostic u4 resource declaration are installed."))

def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,sourceDraws=10,sourcePrograms=6,fixtures=len(result["fixtures"]),output=str(args.output))))

if __name__=="__main__":main()
