#!/usr/bin/env python3
"""Read-only public URP camera API audit and whole-clip-Y adapter algebra.

No Unity, native replay, GPU work, source edits or new resource extraction.
The exact-source arithmetic oracle is reused only for coordinate covariance.
"""
from __future__ import annotations

import argparse
import copy
import hashlib
import json
from pathlib import Path

from outline_vertex_oracle import SOURCE, disassemble, original_outputs, reduction

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / 'Tests~/ZMD_viewer/UnityProject'
HO_URP = Path('D:/Unity_Fork/HoUrp17.3.0')


def need(value, message):
    if not value:
        raise AssertionError(message)


def proof(path):
    raw = path.read_bytes()
    return {'path': str(path), 'bytes': len(raw), 'sha256': hashlib.sha256(raw).hexdigest()}


def excerpt(path, first, last):
    lines = path.read_text(encoding='utf-8-sig').splitlines()
    return {'file': proof(path), 'firstLine': first, 'lastLine': last, 'lines': lines[first-1:last]}


def flip_inputs(inputs):
    result = copy.deepcopy(inputs)
    result['pyy'] *= -1
    result['clipXYWZ'][1] *= -1
    result['previousXYW'][1] *= -1
    result['jitter'][1] *= -1
    for column in result['vpColumns']:
        column[1] *= -1
    return result


def flip_outputs(outputs):
    result = copy.deepcopy(outputs)
    for name in ('positionCS', 'currentExpandedXYW', 'previousExpandedXYW'):
        result[name][1] *= -1
    return result


def error(a, b):
    return max(abs(x-y) for key in ('positionCS', 'currentExpandedXYW', 'previousExpandedXYW') for x, y in zip(a[key], b[key]))


def run(project, ho_urp):
    cache = project / 'Library/PackageCache'
    urps = [path for path in cache.glob('com.unity.render-pipelines.universal@*') if (path / 'Runtime/FrameData/UniversalCameraData.cs').exists()]
    cores = [path for path in cache.glob('com.unity.render-pipelines.core@*') if (path / 'Runtime/RenderGraph/RenderGraph.cs').exists()]
    need(len(urps) == len(cores) == 1, 'Require the sole project resolved URP/Core package sources.')
    urp, core = urps[0], cores[0]
    camera_path = urp / 'Runtime/FrameData/UniversalCameraData.cs'
    camera = camera_path.read_text(encoding='utf-8-sig')
    deprecated = (urp / 'Runtime/Deprecated.cs').read_text(encoding='utf-8-sig')
    temporal = (urp / 'Runtime/TemporalAA.cs').read_text(encoding='utf-8-sig')
    pipeline = (urp / 'Runtime/UniversalRenderPipeline.cs').read_text(encoding='utf-8-sig')
    renderer = (urp / 'Runtime/ScriptableRenderer.cs').read_text(encoding='utf-8-sig')
    utilities = (urp / 'Runtime/RenderingUtils.cs').read_text(encoding='utf-8-sig')
    graph = (core / 'Runtime/RenderGraph/RenderGraph.cs').read_text(encoding='utf-8-sig')
    need('public Matrix4x4 GetProjectionMatrix(int viewIndex = 0)' in camera
         and 'return m_JitterMatrix * m_ProjectionMatrix;' in camera
         and 'internal Matrix4x4 GetProjectionMatrixNoJitter(int viewIndex = 0)' in camera,
         'Review current camera public/internal projection contract.')
    implementation = camera.index('public Matrix4x4 GetGPUProjectionMatrixNoJitter')
    need(camera.rfind('#if URP_COMPATIBILITY_MODE', 0, implementation) > camera.rfind('#endif', 0, implementation)
         and 'public Matrix4x4 GetGPUProjectionMatrixNoJitter(int viewIndex = 0) => default;' in deprecated,
         'Compatibility-only no-jitter public API changed; review the replacement.')
    need('Matrix4x4 jitterMat = Matrix4x4.identity;' in temporal
         and 'bool isJitter = cameraData.IsTemporalAAEnabled();' in temporal
         and 'return antialiasing == AntialiasingMode.TemporalAntiAliasing;' in camera,
         'No-TAA sufficient identity-jitter condition changed.')
    need('cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;' in pipeline,
         'Temporal upscaler prerequisite assignment changed.')
    need('public readonly TextureUVOrigin GetTextureUVOrigin(in TextureHandle textureHandle)' in graph
         and 'return renderGraphContext.GetTextureUVOrigin(textureHandle) == TextureUVOrigin.BottomLeft;' in utilities
         and 'bool yFlipped = SystemInfo.graphicsUVStartsAtTop && RenderingUtils.IsHandleYFlipped(context, in data.target);' in renderer,
         'Current-render-target public flip equivalence changed.')
    ho_camera = ho_urp / 'Runtime/FrameData/UniversalCameraData.cs'
    need(ho_camera.exists(), 'Local HoURP reference is missing.')
    # HoURP may contain unrelated extensions. Assert the same API semantics,
    # not whole-file identity with the registry package actually used by Viewer.
    ho_text = ho_camera.read_text(encoding='utf-8-sig')
    need('internal Matrix4x4 GetProjectionMatrixNoJitter(int viewIndex = 0)' in ho_text
         and 'return m_JitterMatrix * m_ProjectionMatrix;' in ho_text, 'Local HoURP camera contract differs.')

    fixture_path = project / 'TestResults/AkekuriFurNative/outline-vertex-oracle.json'
    fixtures = json.loads(fixture_path.read_text(encoding='utf-8-sig'))
    rows = fixtures['productionGPUFixtures'] + fixtures['supplementaryGPUFixtures']
    need(len(rows) == 33, 'Expected the existing 33 exact-source Outline fixtures.')
    asm = disassemble(SOURCE)
    first = asm.index('lt r1.z, l(0x3f000000), cb3[14].x')
    last = asm.index('mov o7.x, v8.x')
    instructions = [line.strip() for line in asm[first:last+1]]
    cases, maximum, jitter_negative, zero_depth_max = [], 0.0, 0.0, 0.0
    for row in rows:
        base = copy.deepcopy(row['input'])
        # The raw positive-Pyy fixture retains its raw source arithmetic test.
        # Here it is first expressed in the negative-Pyy canonical chart; this
        # adapter test does not rewrite that original fixture's expected result.
        if base['pyy'] > 0:
            base = flip_inputs(base)
        need(base['pyy'] < 0, 'A zero/invalid projection scale is unsupported.')
        expected = original_outputs(instructions, base)
        for target_sign in (-1, 1):
            target = base if target_sign < 0 else flip_inputs(base)
            sy = 1 if target['pyy'] < 0 else -1
            canonical = target if sy == 1 else flip_inputs(target)
            actual = original_outputs(instructions, canonical)
            if sy == -1:
                actual = flip_outputs(actual)
            expected_target = expected if sy == 1 else flip_outputs(expected)
            current_error = error(actual, expected_target)
            need(current_error == 0, 'Whole clip-Y covariance changed original instruction output.')
            maximum = max(maximum, current_error)
            # An omitted jitter-Y conversion must be visible on the positive
            # chart; this rules out only changing Pyy/atan while ignoring input
            # coordinate ownership. Reference arithmetic here is double, not a
            # claim of extra f32 GPU/original instruction precision.
            if sy == -1 and target['jitter'][1] != 0:
                dirty = copy.deepcopy(canonical)
                dirty['jitter'][1] = target['jitter'][1]
                wrong = flip_outputs(original_outputs(instructions, dirty))
                jitter_negative = max(jitter_negative, error(wrong, expected_target))
            zero = copy.deepcopy(target)
            zero['offsetZ'] = 0
            canonical_zero = zero if sy == 1 else flip_inputs(zero)
            output_zero = reduction(canonical_zero)
            depth_error = abs(output_zero['positionCS'][2] - target['clipXYWZ'][3])
            zero_depth_max = max(zero_depth_max, depth_error)
            cases.append({'fixture': row['name'], 'targetPyy': target['pyy'], 'canonicalYScale': sy,
                          'canonicalPyy': canonical['pyy'], 'originalInstructionOutputMaxError': current_error,
                          'zeroDepthOffsetDoubleAlgebraError': depth_error})
    need(jitter_negative > 0 and zero_depth_max < 1e-12, 'Jitter/depth coordinate algebra controls did not discriminate.')
    return {
        'schema': 'endfield-outline-camera-adapter-contract-v1', 'passed': True, 'gpuExecuted': False,
        'project': str(project), 'projectManifest': proof(project / 'Packages/manifest.json'),
        'resolvedURP': str(urp), 'resolvedCore': str(core),
        'sources': {'actualCameraData': proof(camera_path), 'localHoURPCameraData': proof(ho_camera),
                    'deprecatedPublicStubs': proof(urp / 'Runtime/Deprecated.cs'),
                    'temporalAA': proof(urp / 'Runtime/TemporalAA.cs'), 'pipeline': proof(urp / 'Runtime/UniversalRenderPipeline.cs'),
                    'renderer': proof(urp / 'Runtime/ScriptableRenderer.cs'), 'utilities': proof(urp / 'Runtime/RenderingUtils.cs'),
                    'renderGraphContext': proof(core / 'Runtime/RenderGraph/RenderGraph.cs'), 'extractor': proof(Path(__file__))},
        'publicAPIConclusion': {
            'unconditionalPublicNonJitterProjectionAPI': False,
            'compatibilityStubHazard': 'Without URP_COMPATIBILITY_MODE, public GetGPUProjectionMatrix/GetGPUProjectionMatrixNoJitter/IsCameraProjectionMatrixFlipped in Deprecated.cs return default.',
            'sufficientNoJitterGate': 'Current UniversalCameraData.antialiasing != TemporalAntiAliasing. STP/temporal upscalers force this mode beforehand. Conservatively exclude XR and unverified camera overrides.',
            'record': 'Copy current frameData UniversalCameraData.GetProjectionMatrix() and GetViewMatrix() values into pass data. Preserve URP overlay/custom camera projection adjustments; do not substitute Camera.projectionMatrix.',
            'execute': 'For the same declared active attachment as the Outline draw: bool flipped = SystemInfo.graphicsUVStartsAtTop && context.GetTextureUVOrigin(in target) == TextureUVOrigin.BottomLeft; PgpuNJ = GL.GetGPUProjectionMatrix(Pcpu, flipped); VPgpuNJ = PgpuNJ * V.',
            'ownership': 'Publish matrices in that camera RenderGraph pass before its Outline draw. Use values copied from this camera/frame, not CPU last-global shader state. Re-evaluate orientation if the attachment changes.',
            'taaBoundary': 'Generic TAA/STP/upscaler paths need a real public no-jitter producer or explicitly supplied per-camera non-jitter P plus jitter. Current private m_JitterMatrix/internal GetProjectionMatrixNoJitter and internal motion-vector storage are not accessible through an ordinary UPM feature.',
            'minimalFutureInterface': 'Expose the actual GetProjectionMatrixNoJitter(viewIndex), or a distinct non-compatibility public GetGPUProjectionMatrixNoJitter(bool renderIntoTexture,int viewIndex) wrapper. Do not invoke the default-returning legacy stub or infer non-jitter state by deleting projection off-axis terms.',
        },
        'wholeClipYContract': {
            'definition': 'For finite nonzero PgpuNJ.m11 choose s=1 when Pyy<0, otherwise s=-1; S=diag(1,s,1,1), S inverse=S.',
            'canonicalInputs': 'Pcan=S*PgpuNJ; VPcan=S*VPgpuNJ; carrierCan=S*carrierTarget; previousXYWCan=(previous.x,s*previous.y,previous.w); jitterUVCan=(jitterTarget.x,s*jitterTarget.y). Transform the entire clip Y row, including off-axis/translation, not only m11.',
            'unchanged': 'World-space geometric/raster normals and TBN, source mesh/mask UV, screen dimensions/reciprocals, far/orthographic and projection row2 depth coefficients remain unchanged.',
            'call': 'Run the original signed-polynomial half-FOV and geometry with negative Pcan.m11, the canonical full VP linear rows and non-jittered carrier. Apply source raster shift (-2,+2)*carrier.w*jitterUVCan once.',
            'output': 'Return positionTarget=S*positionCan. Also undo Y on current/previous expanded XYW if they are published. Do not publish canonical clip outputs as target raster coordinates.',
            'jitterDerivation': 'If independently valid PgpuNJ and PgpuJ become available, Jclip=PgpuJ*inverse(PgpuNJ) must be verified as a pure clip-translation. Target jitterUV=(-Jclip.m03/2,+Jclip.m13/2). Do not zero arbitrary P.m02/m12: lens shift/off-axis projection can be legitimate.',
            'previousBoundary': 'This covariance test transforms supplied previous XYW consistently; it does not provide previous pose/camera history. A changing previous/current target orientation requires explicit ownership for both.',
        },
        'mathChecks': {'sourceFixtureInput': proof(fixture_path), 'sourceOriginalVS': proof(SOURCE),
                       'sourceFixtureCount': len(rows), 'targetSignCases': len(cases), 'maxOriginalInstructionOutputError': maximum,
                       'wrongJitterYNegativeControlMaxError': jitter_negative, 'zeroOffsetDepthDoubleAlgebraMaxError': zero_depth_max,
                       'cases': cases},
        'scope': 'Offline source-accessibility and coordinate-algebra proof only. Reuses exact original instruction suffix for 66 sign-chart cases. Does not execute candidate GPU geometry, modify production, validate a TAA producer, actual Player backbuffer raster, masks, outline PS, motion vectors or final-frame parity.'}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project', type=Path, default=PROJECT)
    parser.add_argument('--ho-urp', type=Path, default=HO_URP)
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    result = run(args.project, args.ho_urp)
    output = args.output or args.project / 'TestResults/AkekuriFurNative/outline-camera-adapter-contract.json'
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + '\n', encoding='utf-8')
    print(json.dumps({'passed': result['passed'], 'checks': result['mathChecks']['targetSignCases'],
                      'maxError': result['mathChecks']['maxOriginalInstructionOutputError'],
                      'wrongJitterYMaxError': result['mathChecks']['wrongJitterYNegativeControlMaxError'], 'output': str(output)}))
