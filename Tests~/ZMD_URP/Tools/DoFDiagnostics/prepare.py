#!/usr/bin/env python3
"""Prepare a new, hash-bound DoF diagnostic run without launching or editing Unity.

Only self-authored checkers/helpers are distributed. Historical manifests and
their original fixture/oracle files must already exist in the local workspace.
Frozen evidence is read and verified, never rewritten.
"""
from __future__ import annotations

import argparse
import copy
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import shutil
import stat
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
PROJECT = ROOT / 'Tests~/ZMD_viewer/UnityProject'
OUTPUT_ROOT = ROOT / 'Tests~/DoFDiagnostics'
CHECKERS = {
    'depth': 'EndfieldNativeDoFDepthPopulationProbeV3.cs',
    'transport': 'EndfieldNativeDoFInputTransportChecks.cs',
}
RUNS = {'depth': 'depth-population-v4', 'transport': 'input-transport-v3'}
HELPERS = {
    'depth': {'shader': 'DepthPopulationProbe.shader', 'compute': 'DepthPopulationProbe.compute'},
    'transport': {'depthUploadShader': 'EndfieldNativeDoFInputDepthUpload.shader',
                  'transportCompute': 'EndfieldNativeDoFInputTransport.compute'},
}


def identity(path: Path) -> dict:
    path = path.resolve()
    sha = hashlib.sha256()
    with path.open('rb') as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b''):
            sha.update(chunk)
    return {'path': str(path), 'sha256': sha.hexdigest().upper(), 'bytes': path.stat().st_size}


def locate(name: str) -> Path:
    path = Path(name)
    if not path.is_absolute():
        path = ROOT / path
    if path.is_file():
        return path.resolve()
    # Only the two documented project relocations are eligible. No basename or
    # content search may silently substitute a different fixture or report.
    for prior in (ROOT/'Tests~/ZMD_URP/UnityProject', ROOT/'ZMD_viewer/Tests~/UnityProject'):
        if path.is_relative_to(prior):
            relocated = PROJECT / path.relative_to(prior)
            if relocated.is_file():
                return relocated.resolve()
    raise FileNotFoundError(f'Missing pinned local evidence: {path}')


class Pins:
    def __init__(self):
        self.verified: dict[tuple[str, str, int], dict] = {}

    def verify(self, pin: dict) -> dict:
        if not isinstance(pin, dict) or not {'path', 'sha256', 'bytes'} <= pin.keys():
            raise ValueError('Expected a path/sha256/bytes file identity')
        path = locate(pin['path'])
        key = (str(path), str(pin['sha256']).upper(), pin['bytes'])
        if key not in self.verified:
            actual = identity(path)
            if (actual['sha256'], actual['bytes']) != (key[1], key[2]):
                raise ValueError(f'Pinned bytes changed: {path}')
            self.verified[key] = actual
        return {**pin, 'path': str(path)}

    def relocate(self, value):
        if isinstance(value, dict):
            if {'path', 'sha256', 'bytes'} <= value.keys():
                return self.verify(value)
            return {key: self.relocate(child) for key, child in value.items()}
        if isinstance(value, list):
            return [self.relocate(child) for child in value]
        return value


def prepare(probe: str, destination: Path) -> dict:
    destination = Path(os.path.abspath(destination))
    lexical_allowed = Path(os.path.abspath(OUTPUT_ROOT))
    if destination == lexical_allowed or not destination.is_relative_to(lexical_allowed):
        raise ValueError(f'Choose a new named run directory under {lexical_allowed}')
    for ancestor in (destination, *destination.parents):
        if not ancestor.is_relative_to(ROOT):
            break
        if ancestor.is_symlink() or (ancestor.exists() and getattr(ancestor.lstat(), 'st_file_attributes', 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
            raise ValueError(f'Output cannot traverse a symlink or junction: {ancestor}')
    destination = destination.resolve()
    allowed = OUTPUT_ROOT.resolve()
    if destination == allowed or not destination.is_relative_to(allowed) or destination.is_relative_to(PROJECT.resolve()):
        raise ValueError(f'Choose a new named run directory under {allowed}')
    if destination.exists() or destination.is_symlink():
        raise FileExistsError(f'Existing output is never reused: {destination}')
    evidence_path = HERE/'evidence.json'
    evidence = json.loads(evidence_path.read_text(encoding='utf-8-sig'))
    if evidence.get('schema') != 'hoshader.zmd.dof-diagnostics-evidence.v1':
        raise ValueError('Unsupported historical evidence index')
    run = next(item for item in evidence['historicalRuns'] if item['id'] == RUNS[probe])
    pins = Pins()
    manifest_pin = pins.verify(run['files']['manifest'])
    for pin in run['files'].values():
        pins.verify(pin)
    original = json.loads(Path(manifest_pin['path']).read_text(encoding='utf-8-sig'))
    historical_checker = pins.verify(original['preparedChecker'])
    if (original['preparedChecker']['sha256'], original['preparedChecker']['bytes']) != (
            original['productionChecker']['sha256'], original['productionChecker']['bytes']):
        raise ValueError('Historical prepared and production checker identities disagree')
    manifest = copy.deepcopy(original)
    # These two pointers are intentionally revised for this newly prepared run.
    # The original manifest/report and its historical source remain untouched.
    del manifest['preparedChecker'], manifest['productionChecker']
    manifest = pins.relocate(manifest)
    for field, name in HELPERS[probe].items():
        current = identity(HERE/'Source'/name)
        previous = manifest[field]
        if (current['sha256'], current['bytes']) != (previous['sha256'].upper(), previous['bytes']):
            raise ValueError(f'Helper changed from historical inputs: {name}')
        manifest[field] = current
    checker_source = ROOT/'Tests~/ZMD_URP/Editor'/CHECKERS[probe]
    current_checker = identity(checker_source)
    # No directory is created until every required local input has been pinned.
    destination.mkdir(parents=True, exist_ok=False)
    stage = destination/'Stage/Editor'
    stage.mkdir(parents=True)
    for name in CHECKERS.values():
        shutil.copyfile(ROOT/'Tests~/ZMD_URP/Editor'/name, stage/name)
    manifest['preparedChecker'] = identity(stage/CHECKERS[probe])
    manifest['productionChecker'] = {**current_checker, 'path': str(PROJECT/'Assets/Editor'/CHECKERS[probe])}
    manifest_path = destination/'manifest.json'
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    flags = ('-endfieldDepthPopulationManifest', '-endfieldDepthPopulationOutput') if probe == 'depth' else (
        '-endfieldNativeDoFInputManifest', '-endfieldNativeDoFInputOutput')
    method = f'HoShader.ZMD.Tests.{Path(CHECKERS[probe]).stem}.Run'
    result = {
        'schema': 'hoshader.zmd.dof-diagnostics-preparation.v1',
        'preparedUtc': datetime.now(timezone.utc).isoformat(), 'probe': probe,
        'historicalRun': RUNS[probe], 'historicalManifest': manifest_pin,
        'historicalChecker': historical_checker, 'currentChecker': current_checker,
        'installedCheckerRequired': manifest['productionChecker'],
        'checkerChangedSinceHistoricalRun': current_checker['sha256'] != historical_checker['sha256'].upper(),
        'verifiedUniqueInputs': len(pins.verified), 'manifest': identity(manifest_path),
        'project': str(PROJECT.resolve()), 'stage': str(stage),
        'unityProjectWritten': False, 'unityGpuExecuted': False, 'productionDoFAccepted': False,
        'unityArguments': ['-batchmode', '-force-d3d11', '-projectPath', str(PROJECT.resolve()),
                           '-executeMethod', method, flags[0], str(manifest_path),
                           flags[1], str(destination/'Result'), '-logFile', str(destination/'unity.log')],
        'boundary': 'Preparation verifies identities only. Close the existing Unity editor before explicitly copying the two staged checkers into Assets/Editor and running these arguments. Historical failures remain failures; newly revised source has no inherited GPU acceptance.'
    }
    (destination/'preparation.json').write_text(json.dumps(result, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    return result


def main() -> int:
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8')
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--probe', required=True, choices=CHECKERS)
    parser.add_argument('--output', required=True, type=Path, help='New named directory under repository Tests~/DoFDiagnostics')
    args = parser.parse_args()
    try:
        result = prepare(args.probe, args.output)
    except (OSError, ValueError, KeyError, StopIteration) as error:
        print(json.dumps({'prepared': False, 'error': str(error)}, ensure_ascii=False))
        return 1
    print(json.dumps({'prepared': True, **result}, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
