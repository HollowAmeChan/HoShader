# Shader function library

The authoritative, pipeline-independent math lives once in ShaderLibrary~/. Each UPM ships an independent byte-identical copy under its own ShaderLibrary/; consumers require no common runtime UPM.

~~~text
ShaderLibrary~/Shadow/HoThreeBandShadow.hlsl
ShaderLibrary~/Shadow/HoThreeBandShadowParameters.hlsl
<package>/ShaderLibrary/Shadow/HoThreeBandShadow.hlsl
<package>/ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl
~~~

From the repository root:

~~~sh
python Tools~/ShaderLibrary/sync.py --check
python Tools~/ShaderLibrary/sync.py --write
python -m unittest discover -s Tools~/ShaderLibrary/tests -p "test_*.py"
~~~

The default is read-only checking. Edit the authority, then explicitly write its registered mirrors and run semantic/source/GPU checks. Update docs/material-platform/shadow-response-contract.json hashes after an intentional algorithm or declaration change.

manifest.json registers exact package IDs, source paths, mirror paths and existing asset GUIDs. All entries are validated before writes. The writer changes only registered code, keeps existing .meta bytes, and restores missing metadata using registered GUIDs. Paths cannot leave the repository or package library; metadata drift fails instead of assigning new asset identities.

The ownership registry records family-owned variants and external origins; only executable entries are synchronized. Three-band math/parameters, three receiver protocol headers and pure HoPass encoding have executable entries. Material adapters and receiver sampling variants keep their documented differences. The pipeline-local HoPass mirror uses a separate read-only checker, so synchronization still cannot write outside this repository.

Authority shader files require canonical LF newlines before either check or write. This matches the repository *.hlsl text eol=lf rule, so Windows working-tree validation and Linux release checkout use the same byte hashes. CRLF authorities are rejected even when every mirror matches them.

The root authority mirrors renderer identity and the opaque screen receiver to Cloth, Hair, Skin, Environment and Effect URP. The layered screen receiver is mirrored to Cloth, Hair and Skin. Each participating UPM ships its copy under ShaderLibrary/Shadow/Receiver/. HoURP exposes the screen-shadow ABI and the renderer publishes the phase-specific visibility. Stock URP materials use native lighting.

## HoPass encoding

ShaderLibrary~/HoPass/Encoding/HoBufferEncoding.hlsl is the pure wire-encoding authority. Cloth, Hair, Skin (including Eye), Environment and Effect URP each ship an independent ShaderLibrary/HoPass/Encoding mirror. Their Runtime/Shaders adapters retain sampling, alpha/coverage, material evaluation and each pass output signature. Families without a HoPass do not receive unused copies.

The Ho pipeline ships a sixth local copy and keeps Runtime/SurfaceBuffer/Shaders/HoSurfaceBufferCommon.hlsl as a compatible include entry. The external mirror is checked only:

~~~sh
python Tools~/ShaderLibrary/check_ho_pass_encoding.py
python Tools~/ShaderLibrary/check_ho_pass_encoding.py --pipeline-root D:/Unity_Fork/lilToon-URP-Extensions
~~~

The checker reads package identity, code bytes and the registered file GUID; it never writes to either checkout. See docs/material-platform/17-ho-pass-encoding.md for ABI scope and the standalone GPU regression.

## Material buffer writers

Copy `tests/GPU/HoMaterialBufferReadback.cs` into an isolated URP host's `Assets/Editor`.
The host needs the Cloth, Hair, Skin Stylized (including Eye), Environment and Effect URP packages.
Run `HoMaterialBufferReadback.Run` through Unity's batch `-executeMethod` entry point.

This checks the actual geometry, object, surface, semantic and correlated writers with freshly
cleared independent depth attachments. It verifies MRT placement, normal encoding, nearest-surface
selection, both object-ID layouts, cutout coverage and transparent surface exclusion. Zero-owner
geometry cannot claim object/semantic depth; numeric SurfaceBuffer still records it with a valid
writer marker. The normal Forward and camera depth passes are disabled in the fixture, so they
cannot prime the tested depth or make unrelated lighting variants part of the buffer regression.
