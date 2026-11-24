# HoZmdTextureResearch 0.1.0

- Added the independent URP research package; it has no runtime dependency on ZMD_URP or ZMD_viewer.
- Added the Fabric Lab shader with tangent normals, a separate properties layout, derivative-filtered analytic weave, Generic GGX and Source Dry Silk Study models, masked coat, and debug views.
- Added deterministic original woven swatches, Unity staging scene generation, GPU readback checks, and a Fabric Lab Sample registration. Static sample export and native UPM import/reopen have passed in a clean URP-only host.
- Added read-only source UV/material binding export, verified private reference crop extraction, and image-frequency analysis.
- Recorded four Seraph/Yvonne reference crops and their limited-scope findings in the technical documentation.
- Isolated the minimal Fabric Lab host and private ReferenceCrops/LocalReports outside the UPM package; game assets and private crops are never Sample content.

- Added three private periodic grayscale16 smoothness painting studies, with source hashes and seam checks, outside the package.
- Recorded 21 passing GPU checks, including controlled near/far use of the private roughness studies.
- Completed the planned Endministrator Cloth01 supplement: exact scene override association, two D/N/P crops, and two positive-Z RGB normal painting references.
