# Native vertex additional-light arithmetic — batch 11

The installed Standard, Face and Eye vertex programs share a maximum-four-record
additional-light calculation. It can be evaluated locally from explicit records;
no Renderer Feature, native buffer producer or guessed Unity light mapping is
needed. This entrypoint keeps runtime count/record production unavailable until
it has independent evidence.

## Source identity and record contract

Selected Standard VS60/65/69 bytecode is identical, SHA256
`01bab6897692d5ba4b63b29dd7ebd74d66ba50d673d68036ab68195f5e4841a3`.
Face VS60 and Eye VS0 have different complete programs but the same per-record
operation sequence. Each record uses four float4 rows:

| Row | Consumed values |
| --- | --- |
| 0 | Light position xyz; w unused |
| 1 | Raw angular vector xyz; w unused |
| 2 | Distance scale, distance mode, angular scale, angular bias |
| 3 | RGB; w unused |

The distance scale multiplies squared distance. It is not converted from a
guessed radius. The angular vector, RGB and global intensity are used raw,
without normalization or artistic clamps. The selected programs consume count
at byte32 and record rows at bytes144..399 of their object constant buffer.
Global additional intensity is byte3188 for Standard/Face and byte3172 for Eye;
these installed-program offsets are not unknown-build capture offsets.

Count is limited with floating `min(count,4)` and then converted to a signed int
by truncation toward zero. A nonpositive result selects exactly zero RGB and
does not use position, intensity or records. A supplied count below1 is therefore
a valid off branch; an unprovided default0 is not evidence for that state.

## Exact local sequence

For each active record, subtract vertex world position from the supplied light
position. Clamp squared distance to the native bit pattern `0x00800000`, the
minimum positive normal float, then calculate the normalized delta and scaled
distance argument. A coincident vertex/light is not rejected merely for being
coincident; the source clamp defines that calculation.

| Distance mode y | Selected distance factor |
| --- | --- |
| `< -1.5` | Hard cutoff at scaled squared distance1 |
| `[-1.5,-.5]` | `saturate(1-u)^2` |
| `> -.5` | `saturate(1-u*u)^2 / clampedSquaredDistance` |

Both comparisons are strict. Negative distance scale retains its source effect.
The angular term is the squared saturated MAD of the raw angular-vector dot and
its supplied scale/bias. Multiply distance factor by angular factor, then by
global intensity. The first active RGB is MUL; later records accumulate in
original order using MAD. Moving global intensity after the final sum would
change the floating instruction order.

## Availability and supported domains

The reconstruction's independent groups are count1, vertex position2, global
intensity4, and records0..3 at8/16/32/64. All-group mask is127; invalid-domain128
is separate. Count is always explicitly required. A valid active count adds
position, intensity and only the actually consumed records. Missing state is
reported before numerical-domain evaluation and is never replaced by neutral
records or a guessed zero-light state.

The pure result exposes RGB, four weights, active count, conditional required
mask, missing supplied groups, unqualified native groups, invalid state and
completion. Native qualification remains independent of supplied values and
success. Failed calculations retain zero derived RGB/weights with diagnostic
state. Unused records and unused row-w components are not validated as if the
source consumed them.

The supported numerical domain is explicit: nonfinite counts, out-of-range
negative signed conversion, consumed nonfinite inputs and selected-path
overflow report reconstruction invalid128. Extremely large positive finite
counts still cap4. Nonfinite unused records/padding do not affect an inactive
branch. Unselected intermediate overflow must not falsely invalidate a finite
selected source path. No replacement distance epsilon, color/intensity clamp,
integer distance-mode enum or zero-distance shortcut is introduced.

This arithmetic contract is separate from current supplied vertex RGB streams,
actual native record creation/indexing/update lifetime, native source-space
agreement and captured-frame pixel parity. A later production VS binding must
preserve that separation and carry real availability to the complete material
consumers.

## Batch 11 numerical qualification

The combined Unity 6000.3.15f1 / Direct3D11 run passed 8,192 supplied-record
compute cases through the actual include's return and out entrypoints. It
checked 6,301 completed, 1,695 missing and 196 invalid inputs, including 214
explicit off results. The independent scalar oracle does not call production
arithmetic. Sixteen independently specified binary sentinels passed exactly,
including a cancellation case which distinguishes global-before-RGB ordered
accumulation from applying intensity after the sum or reordering records.

Count/mask/domain/completion state, failure initialization and equality of both
entrypoints were exact. Maximum scalar weight error was `7.15255737304688e-7`;
maximum ordered RGB error was `7.62939453125e-6`. Their respective maximum
normalized errors were `0.009904223` and `0.037322754` against the predeclared
`3e-5 + 3e-5*abs(reference)` limits for scalar sqrt versus GPU rsqrt/DP3/MAD.
The finite-domain fixtures separately check strict mode/count boundaries,
native tiny/coincidence, unused padding/records, selected versus unselected
overflow, negative/HDR operands, and global-zero paths without skipping inputs.

The full run totals 77,824 compute samples, 107 material integration checks and
17 Editor input checks, with zero Renderer Features and no shader diagnostics.
The local report is `D:\ZZZ_unpack\work\material-validation\vertex-additional-gpu-report.json`;
the immutable combined snapshot is `qualification-summary-batch11.json` in the
same directory. This batch qualifies the local formula only. Production VS
transport and native count/record/intensity production remain separate work.
