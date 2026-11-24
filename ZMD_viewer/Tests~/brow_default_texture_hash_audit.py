#!/usr/bin/env python3
"""Corroborate Ardelia's default-white Brow texture through two hash paths.

Only existing source, capture logs, descriptors and original BC7 controls are
read. No GPU, Unity, capture manipulation or production modification.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import ntpath
from pathlib import Path
import re
import struct

from outline_material_inputs_audit import (
    ACTORS, INDEX, PROJECT, VS, cbuffer, command, need, one, program, proof,
    read, resource,
)
from fur_resident_hash_audit import CACHED_SOURCE, CAPTURE_ROOT, crc32c, desc_bytes, hex32, source_payload


def snippet(path, start_text, end_text):
    lines = path.read_text(encoding='utf-8-sig').splitlines()
    start = next(i for i, line in enumerate(lines) if start_text in line)
    end = next(i for i in range(start, len(lines)) if end_text in lines[i])
    selected = lines[start:end+1]
    return {'file': proof(path), 'firstLine': start+1, 'lastLine': end+1,
            'sha256': hashlib.sha256('\n'.join(selected).encode()).hexdigest(), 'lines': selected}


def dump_path(capture, lines, binding):
    path = Path(binding['descriptorFile']['path'])
    resolved = path.resolve()
    match = re.fullmatch(r'([0-9a-f]{8})-(.+)\.dsc', resolved.name)
    need(match is not None and resolved.parent.name == 'deduped', 'Descriptor is not linked to a deduped hash filename.')
    logs = [(i+1, line) for i, line in enumerate(lines)
            if '3DMigoto Dumping Texture2D ' in line and path.name in line and ' -> ' in line]
    log_line, log_text = one(logs, 'Require the actual per-draw traditional -> deduped dump log.')
    need(ntpath.basename(log_text.split(' -> ', 1)[1]) == resolved.name, 'Recorded dump target differs from descriptor link.')
    pixels = [str(p) for p in capture.glob(path.stem + '.*') if p.suffix in ('.dds', '.buf', '.bin', '.png', '.jpg')]
    pixels += [str(p) for p in resolved.parent.glob(resolved.stem + '.*') if p.suffix in ('.dds', '.buf', '.bin', '.png', '.jpg')]
    return {'traditionalDescriptor': proof(path), 'resolvedDedupDescriptor': proof(resolved),
            'runtimeResourceHash': binding['resourceHash'], 'dedupCurrentContentHash': match[1],
            'dedupFilenameViewFormat': match[2], 'dumpLogLine': log_line, 'dumpLogText': log_text,
            'capturedPixelFiles': pixels, 'capturedPixelsPresent': bool(pixels)}


def run(capture_root):
    need(crc32c(b'123456789') == 0xe3069283, 'CRC32C standard check failed.')
    actor = ACTORS[1]
    source_root = PROJECT / 'Assets/EndfieldLocal/Ardelia'
    material_path = source_root / 'material_properties.json'
    material = one((x for x in read(material_path)['materials'] if x['name'] == actor['material']), 'Source Hair material missing.')
    slots = {x['slot']: x for x in material['texture_slots']}
    brow = slots['_HairBrowMask']
    need(brow['texture_name'] is None and brow['texture']['path_id'] == 0
         and brow['shader_property']['default_texture'] == {'name': 'white', 'dimension': 'Tex2D'}, 'Original null/default-white authoring slot changed.')
    pixel, asm = program(read(INDEX), actor['ps'], actor['psSHA'])
    first = next(i for i, line in enumerate(asm) if 'sample_b_' in line and 't15.yxzw' in line)
    last = next(i for i in range(first, len(asm)) if 'discard_' in asm[i])
    consumers = [{'line': i+1, 'instruction': asm[i].strip()} for i in range(first,last+1)]
    need(any('sample_b_' in x['instruction'] and 't15.yxzw' in x['instruction'] for x in consumers)
         and any('cb6[12].x' in x['instruction'] for x in consumers), 'Selected source Brow sample/threshold consumer changed.')
    manifest_path = source_root / 'OriginalTextures/unity_texture_payloads.json'
    manifest = read(manifest_path)
    controls = []
    for slot, source_slot in ((1, '_OutlineMask'), (14, '_BaseMap')):
        name = slots[source_slot]['texture_name']
        entry = one((x for x in manifest['textures'] if x['name'] == name), 'Original independent BC7 control missing.')
        payload, evidence = source_payload(manifest_path.parent, entry)
        controls.append((slot, source_slot, entry, payload[:entry['mips'][0]['bytes']], evidence))

    desc = struct.pack('<11I', 4, 4, 1, 1, 29, 1, 0, 0, 8, 0, 0)
    white = bytes([255])*64
    hashes = {'descriptorOnlyCRC32C': hex32(crc32c(desc)),
              'whiteFullTopMip64PlusDescCRC32C': hex32(crc32c(white+desc)),
              'whiteFirstRow16PlusDescCRC32C': hex32(crc32c(white[:16]+desc)),
              'oneChangedLastPixelByteCRC32C': hex32(crc32c(white[:-1]+b'\xfe'+desc)),
              'black64PlusDescCRC32C': hex32(crc32c(bytes(64)+desc)),
              'white64WithUNormInsteadOfSRGBDescCRC32C': hex32(crc32c(white+struct.pack('<11I',4,4,1,1,28,1,0,0,8,0,0)))}
    need(hashes['whiteFullTopMip64PlusDescCRC32C'] == '03d46264'
         and hashes['whiteFirstRow16PlusDescCRC32C'] == 'b7ff7a6e', 'White 16/64-byte dual-hash candidate differs.')
    need(all(hashes[name] != '03d46264' for name in ('descriptorOnlyCRC32C','oneChangedLastPixelByteCRC32C','black64PlusDescCRC32C','white64WithUNormInsteadOfSRGBDescCRC32C')), 'Simple negative hash controls did not discriminate.')
    captures, bc7 = [], []
    for stamp in ('025910','025956','030028'):
        capture = one(capture_root.glob('FrameAnalysis-2026-11-16-'+stamp+'-*'), 'Ardelia capture is not unique.')
        path = one(capture.glob('*-ps-t15=b7ff7a6e-vs='+VS+'-ps='+actor['ps']+'.dsc'), 'Exact source Hair Outline Brow draw missing.')
        event = int(path.name[:6])
        lines = (capture/'log.txt').read_text(encoding='utf-8-sig').splitlines()
        _, shader = command(lines,event,'PSSetShader')
        need(shader[0].endswith('hash='+actor['ps']), 'Selected original Outline PS changed.')
        binding = resource(capture,lines,event,'PS',15,actor['ps'])
        d = binding['descriptor']
        need(d == {'type':'Texture2D','width':'4','height':'4','mips':'1','array':'1','format':'R8G8B8A8_UNORM_SRGB',
                   'msaa':'1','msaa_quality':'0','usage':'DEFAULT','bind_flags':'shader_resource','cpu_access_flags':'0','misc_flags':'0'}, 'Captured Brow descriptor differs from the fixed candidate.')
        dump = dump_path(capture,lines,binding)
        need(dump['runtimeResourceHash']=='b7ff7a6e' and dump['dedupCurrentContentHash']=='03d46264' and not dump['capturedPixelsPresent'], 'Brow runtime/dump hash or no-payload boundary changed.')
        cb, cb_proof = cbuffer(capture,lines,'PS',event,6,None)
        threshold = struct.unpack_from('<f',cb,192)[0]
        need(threshold==.5, 'Captured Brow threshold changed.')
        captures.append({'stamp':stamp,'capture':str(capture),'event':event,'log':proof(capture/'log.txt'),
                         'binding':binding,'dumpHashPath':dump,'materialCB':cb_proof,'threshold':threshold})
        for slot, source_slot, entry, top, payload_proof in controls:
            stage = 'VS' if slot==1 else 'PS'
            binding = resource(capture,lines,event,stage,slot,actor['ps'])
            dump = dump_path(capture,lines,binding)
            packed = desc_bytes(binding['descriptor'])
            candidate = hex32(crc32c(top+packed))
            changed = hex32(crc32c(bytes([top[0]^1])+top[1:]+packed))
            changed_desc = bytearray(packed);changed_desc[16]^=1
            wrong_desc = hex32(crc32c(top+changed_desc))
            need(candidate==binding['resourceHash']==dump['dedupCurrentContentHash'] and changed!=candidate and wrong_desc!=candidate, 'Independent original BC7 dump-path control failed.')
            bc7.append({'stamp':stamp,'event':event,'sourceSlot':source_slot,'sourceTexture':entry['name'],
                        'sourcePayload':payload_proof,'topMipBytes':len(top),'topMipSHA256':hashlib.sha256(top).hexdigest(),
                        'binding':binding,'dumpHashPath':dump,'topMipPlusDescCRC32C':candidate,
                        'oneChangedTopByteCRC32C':changed,'oneChangedFormatBitCRC32C':wrong_desc,'passed':True})

    frame = CACHED_SOURCE/'DirectX11/FrameAnalysis.cpp'
    device = CACHED_SOURCE/'DirectX11/HackerDevice.cpp'
    source = {'runtimeLogUsesResourceHandleHash':snippet(frame,'void FrameAnalysisContext::FrameAnalysisLogResourceHashInline','if (orig_hash != hash)'),
              'creationDataThenDescriptor':snippet(device,'hash = data_hash = CalcTexture2DDataHash(pDesc, pInitialData);','LogDebug("  InitialData = %p, hash = %08lx'),
              'dedupMapsCurrentSubresource0AndAccurateRehashes':snippet(frame,'const wchar_t* FrameAnalysisContext::dedupe_tex2d_filename','return traditional_filename;'),
              'dumpDescriptorUsesOriginalDesc':snippet(frame,'if (analyse_options & FrameAnalysisOptions::FMT_DESC)','link_deduplicated_files(filename.c_str(), save_filename.c_str());'),
              'currentResourceDescPreservedBeforeStaging':snippet(frame,'void FrameAnalysisContext::Dump2DResource(ID3D11Texture2D *resource','Dump2DResourceImmediateCtx(staging, filename, desc, format);')}
    return {'schema':'endfield-brow-default-white-hash-candidate-v1','passed':True,'gpuExecuted':False,
            'classification':'SOURCE_DEFAULT_AND_CURRENT_DUMP_HASH_CORROBORATED_WHITE_CANDIDATE',
            'extractor':proof(Path(__file__)),'sourceMaterial':proof(material_path),'sourceSlot':brow,
            'sourcePixelProgram':pixel,'sourceBrowConsumers':consumers,'captures':captures,
            'candidateDescriptor44BytesHex':desc.hex(),'candidateRGBA8TopMipBytes':64,'candidateValue':[1,1,1,1],
            'candidateHashes':hashes,'independentBC7Controls':bc7,'sourceHashPaths':source,
            'conclusions':{
                'drawEvents':[x['event'] for x in captures], 'sourceDefaultWhiteProven':True,
                'dedupFilenameIsSeparateCurrentContentRehash':True,'runtimeHashIsResourceHandleHashNotSRVViewHash':True,
                'currentDumpWhiteCandidateCorroborated':True,'legacy16ByteWhitePrefixAlsoCorroboratesRuntimeHash':True,
                'legacyHashFunctionBodyRecovered':False,'typelessOrUNormCreationExplanationRequired':False,
                'capturedPixelPayloadPresent':False,'cryptographicCapturedByteParityProven':False,
                'consumerCandidateEffect':'Uniform white remains1 under sRGB decode and linear-repeat sampling; R=1 passes the captured0.5 Brow threshold. This is the source-default/hash-corroborated candidate, not an observed captured pixel value.'},
            'boundaries':[
                'Cached source explicitly distinguishes creation/legacy resource hash from Map(subresource0) accurate current-content dedup rehash; the recorded traditional->dedup log independently agrees.',
                'CalcTexture2DDataHash/Accurate/DescHash bodies are absent from this source cache. Six separately bound original BC7 controls corroborate the modeled full-top-mip plus44-byte descriptor CRC32C.',
                'The16-byte white-prefix match is numerical corroboration, not proof that every legacy uncompressed texture hashes exactly its first row.',
                'The cached source snapshot is not independently tied to the capture DLL build commit. Descriptor files contain no captured pixels or SHA256;32-bit CRC collisions remain possible.',
                'No SRV-format/typeless reinterpretation is needed to explain these two hash values, but historical creation descriptor/upload data are not independently dumped.']}


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture-root',type=Path,default=CAPTURE_ROOT)
    parser.add_argument('--output',type=Path,default=PROJECT/'TestResults/ArdeliaFurSource/brow-default-white-hash-audit.json')
    args=parser.parse_args()
    result=run(args.capture_root)
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,indent=2,ensure_ascii=False,allow_nan=False)+'\n',encoding='utf-8')
    print(json.dumps({'passed':result['passed'],'classification':result['classification'],
                      'events':result['conclusions']['drawEvents'],'bc7Controls':len(result['independentBC7Controls'])}))
