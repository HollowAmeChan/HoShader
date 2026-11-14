"""Build a local, hash-bound consumer contract from unchanged Uber304 replays.

Does not execute the GPU, alter original inputs or copy game payloads into UPM.
The LUTs were built by the complete original LUT program, not an identity LUT.
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest().upper()


def main():
    parser = argparse.ArgumentParser(__doc__)
    parser.add_argument('--experiments', type=Path, default=Path(
        'D:/ZMD_unpack/work/native_dxbc_replay/uber304-experiments.json'))
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    experiments = json.loads(args.experiments.read_text(encoding='utf-8-sig'))
    assert experiments['schema'] == 'endfield-original-uber304-experiments-v1'
    assert experiments['bloomDisabled'] and experiments['exposureIsControlled']
    rows = []
    for entry in experiments['entries']:
        assert digest(entry['input']) == entry['inputSha256']
        original = json.loads(Path(entry['input']).read_text(encoding='utf-8-sig'))
        report_path = Path(original['output'])/'replay-report.json'
        report = json.loads(report_path.read_text(encoding='utf-8-sig'))
        assert report['passed'] and report['originalPixelShaderUnchanged']
        assert original['pixelSha256'] == report['pixelShader']['sha256'] == (
            '66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055')
        assert digest(original['pixelShader']) == original['pixelSha256']
        assert report['inputSha256'] == entry['inputSha256']
        constants = {(c['stage'], c['slot']): c['values'] for c in original['constants']}
        for c in report['constants']:
            values = constants[c['Stage'], c['Slot']]
            packed = struct.pack('<'+'f'*len(values), *values)
            assert hashlib.sha256(packed).hexdigest().upper() == c['sha256']
            assert len(packed) == c['bytes']
        ps0, ps1 = constants['PS', 0], constants['PS', 1]
        textures = {t['slot']: t for t in original['textures']}
        resources = {r['Slot']: r for r in report['resources'] if r['type'] == 'Texture'}
        converted = []
        for slot, fmt, stride in ((0, 'R32G32B32A32_Float', 16), (1, 'R16G16B16A16_Float', 8)):
            t, resource = textures[slot], resources[slot]
            assert t['path'] == resource['Path'] and t['format'] == resource['format'] == fmt
            assert t['rowPitch'] == resource['RowPitch'] == t['width']*stride
            raw = Path(t['path']).read_bytes()
            assert len(raw) == t['rowPitch']*t['height'] == resource['bytes']
            assert digest(t['path']) == resource['sha256']
            converted.append(dict(path=t['path'], sha256=resource['sha256'], width=t['width'],
                height=t['height'], format=fmt, bytes=len(raw)))
        target = report['renderTargets'][0]
        assert target['format'] == 'R32G32B32A32_Float' and target['nonfiniteComponents'] == 0
        assert digest(target['path']) == target['sha256']
        assert Path(target['path']).stat().st_size == entry['width']*entry['height']*16
        vector = lambda values, index: values[index*4:index*4+4]
        rows.append(dict(name=entry['name'], width=entry['width'], height=entry['height'],
            candidate=entry['candidate'], orientationControl=entry['orientationControl'],
            flips=entry['flips'], source=converted[0], lut=converted[1],
            originalInput=entry['input'], originalInputSha256=entry['inputSha256'],
            originalReport=str(report_path), originalReportSha256=digest(report_path),
            expected=target['path'], expectedSha256=target['sha256'],
            screenSize=vector(ps0,0), exposure=vector(ps0,27), lutParams=vector(ps1,7),
            vignette1=vector(ps1,1), vignette2=vector(ps1,2), vignetteColor=vector(ps1,4),
            split0=vector(ps1,26), split1=vector(ps1,27), split2=vector(ps1,28)))
    result = dict(schema='endfield-original-post-consumer-fixtures-v1',
        experiments=str(args.experiments.resolve()), experimentsSha256=digest(args.experiments),
        originalPixelShaderSha256=experiments['originalShaders']['pixel']['sha256'],
        absoluteTolerance=2e-5, relativeTolerance=2e-5,
        bloomDisabled=True, exposureIsControlled=True, environmentWinnerObserved=False,
        originalGameFrame=False, rows=rows)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    data = json.dumps(result, indent=2).encode('utf-8')
    if args.output.exists() and args.output.read_bytes() != data:
        raise FileExistsError('Refusing to replace a different fixture contract: '+str(args.output))
    args.output.write_bytes(data)
    print(json.dumps(dict(path=str(args.output.resolve()), sha256=digest(args.output), rows=len(rows))))


if __name__ == '__main__':
    main()
