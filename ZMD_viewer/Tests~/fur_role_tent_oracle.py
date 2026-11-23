#!/usr/bin/env python3
"""Execute original Fur Role9 bias/transform/tent DXBC slices offline.

Hardware comparisons are intercepted, not simulated. Basis responses recover
the nine original tap weights; the GPU test samples these taps on its actual
D16 comparison texture. This does not execute the full original pixel shader.
"""
from __future__ import annotations
import argparse
import json
import math
from pathlib import Path
import re
import struct
from fur_instruction_oracle import PS_SHA, SOURCE_ROOT, SliceMachine, disassemble, f32, sha, source_slice, split_arguments

OUTPUT = Path(__file__).resolve().parents[2] / 'Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/fur-role-tent-fixtures.json'


class RoleMachine(SliceMachine):
    def __init__(self, registers, basis=None):
        super().__init__(registers)
        self.basis = basis

    def run(self, instructions):
        for line in instructions:
            opcode, _, arguments = line.partition(' ')
            args = split_arguments(arguments)
            if opcode.startswith('sample_c_lz'):
                index = len(self.samples)
                uv = self.read(args[1])[:2]
                reference = self.read(args[-1])[0]
                value = (1.0 if index == self.basis else 0.0) if self.basis is not None else (index + 1) / 16
                self.samples.append({'index': index, 'uv': uv, 'compareDepth': reference, 'diagnosticSample': value})
                self.write(args[0], [value] * 4)
            else:
                super().run([line])
        return self


def exact_slice(readable, exact, first, last):
    result = source_slice(readable, first, last)
    lines = exact[result['firstDisassemblyLine'] - 1:result['lastDisassemblyLine']]
    # This fixture registry intentionally describes the single displayed role0.
    # Source index/range selection is audited independently from this slice.
    lines = [re.sub(r'cb5\[r(?:2\.w|8\.y) \+ (\d+)\]', lambda m: f'cb5[{m[1]}]', line.strip()) for line in lines]
    lines = [line for line in lines if not line.startswith('ishl r8.y,')]
    result['originalHexInstructionsSHA256'] = sha('\n'.join(exact[result['firstDisassemblyLine'] - 1:result['lastDisassemblyLine']]).encode())
    result['instructions'] = lines
    result['specialization'] = 'Original dynamic role-index references specialized to validated role0; source arithmetic unchanged'
    return result


def row_fixture(name, position, normal, matrix, tile=(0, 0, 1, 1), size=(64, 32), bias=(0, 0), light=(0, 1, 0), strength=1):
    return dict(name=name, positionWS=position, normalWS=normal, worldToShadowColumns=matrix,
                tile=list(tile), atlasInfo=[1 / size[0], 1 / size[1], *size], bias=list(bias), lightRay=list(light), strength=strength)


def evaluate(item, bias_slice, kernel):
    registers = {'r2': [0] * 4, 'r6': [*item['positionWS'], 0], 'r9': [*item['normalWS'], 0],
                 'cb5[188]': [*item['bias'], 0, 0], 'cb5[203]': [*item['lightRay'], 0],
                 'cb5[218]': item['tile'], 'cb5[233]': item['atlasInfo']}
    for c in range(4):
        registers[f'cb5[{128 + c}]'] = item['worldToShadowColumns'][c * 4:c * 4 + 4]
    state = RoleMachine(registers).run(bias_slice['instructions'])
    shadow = state.registers['r22'][:3]
    depth = state.registers['r5'][2]
    item['shadowCoord'] = shadow
    item['compareDepth'] = depth
    item['domainValid'] = 0 < shadow[0] < 1 and 0 < shadow[1] < 1 and depth < 1
    item['taps'] = []
    if item['domainValid']:
        captured = RoleMachine(state.registers).run(kernel['instructions'])
        if len(captured.samples) != 9:
            raise ValueError('The exact role kernel no longer executes nine comparisons')
        for i, sample in enumerate(captured.samples):
            basis = RoleMachine(state.registers, basis=i).run(kernel['instructions'])
            item['taps'].append(dict(sample, weight=basis.registers['r2'][3]))
        item['expectedRawDiagnostic'] = captured.registers['r2'][3]
        weight_sum = sum(t['weight'] for t in item['taps'])
        if abs(weight_sum - 1) > 1e-6:
            raise ValueError(f'Original tent weights do not sum to one: {item["name"]}: {weight_sum}')
    else:
        item['expectedRawDiagnostic'] = 1.0
    item['expectedStrengthenedDiagnostic'] = f32(item['strength'] * (item['expectedRawDiagnostic'] - 1) + 1)
    return item


def run(capture):
    path = SOURCE_ROOT / (PS_SHA.upper() + '.dxbc')
    readable, exact = disassemble(path, PS_SHA), disassemble(path, PS_SHA, 0x80)
    if len(readable) != len(exact):
        raise ValueError('Hex and readable instruction layouts differ')
    bias_slice = exact_slice(readable, exact, 'dp3 r5.z, r9.xyzx, cb5[r2.w + 203].xyzx', 'max r5.z, r22.z, l(0.010000)')
    kernel = exact_slice(readable, exact, 'mad r22.xy, r22.xyxx, cb5[r2.w + 218].zwzz, cb5[r2.w + 218].xyxx', 'min r2.w, r2.w, l(1.000000)')
    identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]
    fixtures = []
    for ix, fx in enumerate([-.375, 0, .375]):
        for iy, fy in enumerate([-.375, 0, .375]):
            fixtures.append(row_fixture(f'fraction-{ix}-{iy}', [(23 + fx) / 64, (13 + fy) / 32, .55], [0, 1, 0], identity))
    for name, position in [('outside-x0', [0, .5, .5]), ('outside-x1', [1, .5, .5]),
                           ('outside-y', [.5, -.1, .5]), ('outside-z1', [.5, .5, 1]), ('depth-clamp', [.5, .5, -.5])]:
        fixtures.append(row_fixture(name, position, [0, 1, 0], identity))
    fixtures.append(row_fixture('nonidentity-tile', [.35, .65, .4], [0, 1, 0], identity, (.125, .125, .5, .5), strength=.4))
    fixtures.append(row_fixture('slope-bias', [.4, .5, .6], [.6, 0, .8], identity,
                                bias=(.02, .04), light=(0, .6, .8), strength=.7))
    fixtures.append(row_fixture('fraction-face-factor', [.4, .5, .6], [.3, 0, .4], identity,
                                bias=(.02, .04), light=(0, .6, .8), strength=.7))
    no_divide = identity.copy(); no_divide[3] = .7; no_divide[7] = -.2; no_divide[15] = 2
    fixtures.append(row_fixture('no-perspective-divide', [.4, .5, .6], [0, 1, 0], no_divide))
    capture_evidence = None
    if capture:
        pool = (capture / 'deduped/f599c23e.buf').read_bytes()
        block = pool[151040:157440]
        if sha(block) != '461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe':
            raise ValueError('Captured ShadowData SHA differs')
        values = struct.unpack('<1600f', block)
        row = lambda n: list(values[4*n:4*n+4])
        role_word = struct.unpack_from('<I', pool, 131328 + 5*16 + 8)[0]
        source_role = int(math.log2(role_word) - 8)
        if source_role != 0 or not 0 <= math.log2(role_word) - 8 < row(234)[2]:
            raise ValueError('Captured Fur does not select role0')
        for i, p in enumerate([[-300, 300, -300], [-300, 301, -300], [-299.7, 300.3, -300.2]]):
            fixtures.append(row_fixture(f'captured-role0-{i}', p, [0, 1, 0], sum([row(n) for n in range(128, 132)], []),
                                        row(218), tuple(map(int, row(233)[2:])), row(188)[:2], row(203)[:3], row(34)[0]))
        capture_evidence = dict(shadowDataSHA256=sha(block), roleWord=role_word, selectedRole=source_role,
                                sourceRoleCount=row(234)[2], strength=row(34)[0])
    fixtures = [evaluate(x, bias_slice, kernel) for x in fixtures]
    evidence = [{k: v for k, v in x.items() if k != 'instructions'} for x in [bias_slice, kernel]]
    return dict(schema='endfield-fur-role9-original-taps-v1', sourcePS=PS_SHA, literalEncoding='Hex float32 immediates',
                scope='Original role0 bias/matrix and tent arithmetic; comparison values intercepted. GPU must sample returned taps on the same actual comparison texture as production. Not full original PS/image parity.',
                sourceSlices=evidence, captureEvidence=capture_evidence, fixtures=fixtures)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--capture', type=Path)
    parser.add_argument('--output', type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run(args.capture)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(dict(status='PASS', fixtures=len(result['fixtures']), output=str(args.output))))


if __name__ == '__main__':
    main()
