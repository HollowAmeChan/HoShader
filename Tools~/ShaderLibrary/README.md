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

The ownership registry is inventory only. Receiver variants, RTGI, Ho pass encoding and family adapters are never copied automatically. Their current differences and owners are documented in docs/material-platform/16-shader-function-library.md; adding any to executable entries requires an explicit contract review.

Authority shader files require canonical LF newlines before either check or write. This matches the repository *.hlsl text eol=lf rule, so Windows working-tree validation and Linux release checkout use the same byte hashes. CRLF authorities are rejected even when every mirror matches them.
