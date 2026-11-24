using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>
    /// Sends an in-memory fullscreen mesh through the real Character ForwardLit
    /// pass. Expected albedo is from the hash-locked original-DXBC fixture set.
    /// No scene, asset, or saved material is modified.
    /// </summary>
    public static class EndfieldFurDyeForwardChecks
    {
        const string ShaderName = "HoShader/Endfield/URP/Character";
        const string DyeKeyword = "_CHARACTER_FUR_DYE";
        const string FurKeyword = "_CHARACTER_FUR";

        [Serializable] sealed class FixtureDocument
        {
            public string schema, sourcePS;
            public bool passed;
            public Fixture[] dyeGPUFixtures;
        }
        [Serializable] sealed class Fixture
        {
            public string name;
            public float[] albedoBeforeLayerTint, layerTintFactor, dyeRGB, baseUV, baseST, dyeST;
            public float[] expectedRGB, disabledExpectedRGB, expectedDyeUV;
            public float dyeIntensity, sourceAlpha;
        }
        [Serializable] sealed class Row
        {
            public string name, control;
            public Vector4 actual, expected;
            public float maxError, tolerance;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public bool passed, shaderErrorsCheckedAfterEveryDraw, nativeBiasPrecedencePassed;
            public int sourceFixtureDraws, mipControlDraws, spatialControlDraws;
            public string graphicsApi, colorSpace, sourcePS;
            public string fixtureSchema, fixtureInputSHA256;
            public float maxError;
            public string scope = "Actual Character ForwardLit, _CHARACTER_FUR and _CHARACTER_FUR_DYE variants, DebugMode=1 albedo cutpoint. Original-DXBC fixtures contain already-decoded raw color uniforms; MPB SetVector injects those values without ordinary ShaderLab Color serialization/conversion. Synthetic textures only; no importer/color-serialization, captured BC7 payload, full scene, lighting, animation, or final-frame parity.";
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11,
                "The production Fur Forward probe is scoped to the original Viewer D3D11 device.");
            Need(QualitySettings.activeColorSpace == ColorSpace.Linear,
                "The source Dye fixture expects already-decoded linear RGB.");
            string fixturePath = Environment.GetEnvironmentVariable("ENDFIELD_FUR_DYE_FIXTURES");
            if (string.IsNullOrWhiteSpace(fixturePath))
                fixturePath = "TestResults/ArdeliaFurSource/fur-variant-source-audit.json";
            Need(File.Exists(fixturePath), "Generate the source fixtures with fur_variant_source_audit.py.");
            FixtureDocument document = JsonUtility.FromJson<FixtureDocument>(File.ReadAllText(fixturePath));
            Need(document != null && document.passed
                && document.schema == "endfield-fur-active-variant-source-audit-v2"
                && document.sourcePS == "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                && document.dyeGPUFixtures != null && document.dyeGPUFixtures.Length >= 60,
                "Require hash-locked original Dye fixtures; do not derive expectations from the production shader.");

            Shader shader = Shader.Find(ShaderName);
            Need(shader != null && shader.isSupported, "The production Character shader is not available.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            int pass = material.FindPass("ForwardLit");
            Need(pass >= 0, "The production ForwardLit pass is missing.");
            var mesh = CreateFullscreenMesh();
            var white = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            white.SetPixel(0, 0, Color.white); white.Apply(false, false);
            var dye = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            dye.Apply(false, false);
            var target = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            var readback = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true)
            { hideFlags = HideFlags.HideAndDontSave };
            var command = new CommandBuffer { name = "Actual Character ForwardLit Fur Dye source fixtures" };
            var report = new Report
            {
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = QualitySettings.activeColorSpace.ToString(),
                sourcePS = document.sourcePS,
                shaderErrorsCheckedAfterEveryDraw = true
            };
            var oldTarget = RenderTexture.active;
            report.fixtureSchema=document.schema;
            using(var sha=SHA256.Create())
                report.fixtureInputSHA256=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(fixturePath))).Replace("-","").ToLowerInvariant();
            Vector4 oldCamera = Shader.GetGlobalVector("_WorldSpaceCameraPos");
            Vector4 oldActorSampling = Shader.GetGlobalVector("_EndfieldNativeSurfaceSampling");
            Vector4 oldCameraBias = Shader.GetGlobalVector("_EndfieldNativeMipBias");
            Vector4 oldUrpBias = Shader.GetGlobalVector("_GlobalMipBias");
            Vector4 oldMainPosition = Shader.GetGlobalVector("_MainLightPosition");
            Color oldMainColor = Shader.GetGlobalColor("_MainLightColor");
            bool oldSrgbWrite = GL.sRGBWrite;
            bool oldAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            try
            {
                Need(target.Create(), "RGBAFloat Forward target creation failed.");
                Configure(material, white, dye);
                SetActorBias(command, new Vector4(1, -1, 0, 0), new Vector4(1, 3, 0, 0), 4);
                ShaderUtil.allowAsyncCompilation = false;

                // Sample across base colors, dye colors, intensity, and signed
                // dye STs while exercising the real production pass.
                int[] selected = { 0, 1, 2, 3, 14, 29, 46, 59 };
                foreach (int index in selected)
                {
                    Fixture fixture = document.dyeGPUFixtures[index];
                    Need(fixture != null && fixture.expectedRGB?.Length == 3
                        && fixture.disabledExpectedRGB?.Length == 3 && fixture.expectedDyeUV?.Length == 2
                        && fixture.baseST?.Length == 4 && fixture.dyeST?.Length == 4,
                        "Incomplete original-DXBC fixture at index " + index);
                    SetMeshBaseUV(mesh, fixture);
                    SetDyeTexel(dye, fixture.dyeRGB);
                    ConfigureMaterial(material, fixture, enabled: true, intensity: fixture.dyeIntensity);
                    ShaderUtil.CompilePass(material, pass, true);
                    CheckShaderErrors(shader, "compile enabled " + fixture.name);
                    Vector4 actual = Draw(command, material, mesh, pass, target, readback, shader, fixture.name + " enabled");
                    AddRow(fixture.name, "keyword enabled; original intensity", actual,
                        V(fixture.expectedRGB, 1), 5e-6f);
                    report.sourceFixtureDraws++;

                    ConfigureMaterial(material, fixture, enabled: false, intensity: fixture.dyeIntensity);
                    ShaderUtil.CompilePass(material, pass, true);
                    CheckShaderErrors(shader, "compile disabled " + fixture.name);
                    actual = Draw(command, material, mesh, pass, target, readback, shader, fixture.name + " disabled");
                    AddRow(fixture.name, "keyword disabled; source layer tint only", actual,
                        V(fixture.disabledExpectedRGB, 1), 5e-6f);
                    report.sourceFixtureDraws++;

                    // The source selected shader has no _FurDyeEnable cbuffer
                    // uniform. A bound map and nonzero inspector property alone
                    // must not turn on the compiled keyword.
                    ConfigureMaterial(material, fixture, enabled: false, intensity: fixture.dyeIntensity);
                    material.SetFloat("_FurDyeEnable", 1);
                    actual = Draw(command, material, mesh, pass, target, readback, shader, fixture.name + " property-only control");
                    AddRow(fixture.name, "texture/property present; source keyword absent", actual,
                        V(fixture.disabledExpectedRGB, 1), 5e-6f);
                    report.sourceFixtureDraws++;
                }

                CheckProductionNativeBias(document.dyeGPUFixtures[0]);
                CheckProductionSpatialUV();
                report.nativeBiasPrecedencePassed = true;
                report.passed = report.nativeBiasPrecedencePassed && report.rows.Count == 31
                    && report.rows.TrueForAll(row => row.passed);
                Directory.CreateDirectory("TestResults/ArdeliaFurSource");
                File.WriteAllText("TestResults/ArdeliaFurSource/fur-dye-forward-gpu.json",
                    JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_FUR_DYE_FORWARD passed={report.passed} sourceDraws={report.sourceFixtureDraws} mipDraws={report.mipControlDraws} spatialDraws={report.spatialControlDraws} maxError={report.maxError:R}");
                Need(report.passed, "The real Character ForwardLit Dye variant differs from source fixtures; inspect fur-dye-forward-gpu.json.");

                void CheckProductionSpatialUV()
                {
                    var pattern=new Texture2D(4,4,TextureFormat.RGBAFloat,false,true)
                    { hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                    var referenceShader=Shader.Find("Hidden/HoShader/Endfield/Tests/FurDye");
                    Need(referenceShader!=null,"Stage the source-UV reference sampling helper.");
                    var reference=new Material(referenceShader){hideFlags=HideFlags.HideAndDontSave};
                    try
                    {
                        for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                            pattern.SetPixel(x,y,new Color((x+1)*.18f,(y+1)*.16f,((x+2*y)%4+1)*.21f,(x+y)%2));
                        pattern.Apply(false,false);
                        reference.SetTexture("_ProbeDyeTex",pattern);
                        reference.SetFloat("_ProbeMode",2);reference.SetFloat("_ProbeMipBias",0);
                        reference.SetFloat("_ProbeScreenUV",0);
                        reference.SetVector("_ProbeBaseST",new Vector4(1,1,0,0));
                        reference.SetVector("_ProbeDyeST",new Vector4(1,1,0,0));
                        ShaderUtil.CompilePass(reference,0,true);CheckShaderErrors(referenceShader,"source UV reference");
                        foreach(int index in new[]{0,14,29,46,59})
                        {
                            var f=document.dyeGPUFixtures[index];
                            // Tap location comes from executed original DXBC,
                            // not the production inverse-ST function. Sample
                            // the same float texture to isolate binding/UVs.
                            reference.SetVector("_ProbeBaseUV",new Vector4(f.expectedDyeUV[0],f.expectedDyeUV[1],0,0));
                            command.Clear();command.SetRenderTarget(target);
                            command.SetViewport(new Rect(0,0,16,16));command.ClearRenderTarget(false,true,Color.magenta);
                            command.DrawProcedural(Matrix4x4.identity,reference,0,MeshTopology.Triangles,3,1);
                            Graphics.ExecuteCommandBuffer(command);RenderTexture.active=target;
                            readback.ReadPixels(new Rect(0,0,16,16),0,0);readback.Apply(false,false);
                            Color originalUVSample=readback.GetPixel(8,8);
                            CheckShaderErrors(referenceShader,"source UV readback");
                            SetMeshBaseUV(mesh,f);ConfigureMaterial(material,f,true,1);
                            material.SetTexture("_FurDyeMap",pattern);
                            Vector4 actual=Draw(command,material,mesh,pass,target,readback,shader,f.name+" spatial ST");
                            AddRow(f.name,"source-DXBC UV on same spatial texture versus actual Forward ST binding",actual,
                                V(SourceDye(f,originalUVSample,1),1),5e-6f);
                            report.spatialControlDraws++;
                        }
                    }
                    finally {material.SetTexture("_FurDyeMap",dye);Object.DestroyImmediate(pattern);Object.DestroyImmediate(reference);}
                }

                void CheckProductionNativeBias(Fixture fixture)
                {
                    // A 16x16 constant-per-mip texture and varying UVs expose
                    // SampleBias in the real Forward pass. Source geometry has
                    // base implicit LOD≈2; actor bias -1 must beat camera +3
                    // and URP +4, selecting mip 1. Actor-off then selects mip 4.
                    var mippedDye = new Texture2D(16, 16, TextureFormat.RGBAFloat, true, true)
                    { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                    try
                    {
                        var mipColors = new[] {
                            new Color(.12f,.17f,.22f,1), new Color(.27f,.33f,.39f,1),
                            new Color(.43f,.49f,.55f,1), new Color(.61f,.67f,.73f,1),
                            new Color(.79f,.85f,.91f,1)
                        };
                        for (int mip = 0; mip < mippedDye.mipmapCount; mip++)
                        {
                            int size = Mathf.Max(1, 16 >> mip);
                            var texels = new Color[size * size];
                            for (int i = 0; i < texels.Length; i++) texels[i] = mipColors[mip];
                            mippedDye.SetPixels(texels, mip);
                        }
                        mippedDye.Apply(false, false);
                        material.SetTexture("_FurDyeMap", mippedDye);
                        ConfigureMaterial(material, fixture, enabled: true, intensity: 1);
                        SetMeshUVs(mesh, new[] { new Vector2(.25f,.25f), new Vector2(8.25f,.25f), new Vector2(.25f,8.25f) });
                        material.SetVector("_BaseMap_ST", new Vector4(1,1,0,0));
                        material.SetVector("_FurDyeMap_ST", new Vector4(1,1,0,0));
                        ShaderUtil.CompilePass(material, pass, true);
                        CheckShaderErrors(shader, "compile actor native-bias variant");

                        SetActorBias(command, new Vector4(1, -1, 0, 0), new Vector4(1, 3, 0, 0), 4);
                        Vector4 actor = Draw(command, material, mesh, pass, target, readback, shader, "actor-bias-priority");
                        AddRow("native bias", "actor override -1 beats camera +3 / URP +4", actor,
                            V(SourceDye(fixture, mipColors[1], 1),1), 5e-6f);
                        report.mipControlDraws++;

                        SetActorBias(command, Vector4.zero, new Vector4(1, 3, 0, 0), 4);
                        Vector4 camera = Draw(command, material, mesh, pass, target, readback, shader, "camera native-bias fallback");
                        float[] cameraExpected = SourceDye(fixture, mipColors[4], 1);
                        AddRow("native bias", "camera fallback +3 beats URP +4", camera,
                            new Vector4(cameraExpected[0],cameraExpected[1],cameraExpected[2],1), 5e-6f);
                        report.mipControlDraws++;
                        Need(Mathf.Max(Mathf.Abs(actor.x-camera.x),Mathf.Abs(actor.y-camera.y),Mathf.Abs(actor.z-camera.z)) > .05f,
                            "The real Forward pass did not respond to actor/camera native sampling bias.");
                    }
                    finally
                    {
                        material.SetTexture("_FurDyeMap", dye);
                        Object.DestroyImmediate(mippedDye);
                    }
                }

                void AddRow(string name, string control, Vector4 actual, Vector4 expected, float tolerance)
                {
                    float maxError = 0;
                    for (int channel = 0; channel < 4; channel++)
                    {
                        Need(float.IsFinite(actual[channel]), "Non-finite Forward output at " + name + " / " + control);
                        maxError = Mathf.Max(maxError, Mathf.Abs(actual[channel] - expected[channel]));
                    }
                    bool passed = maxError <= tolerance;
                    report.rows.Add(new Row { name = name, control = control, actual = actual,
                        expected = expected, maxError = maxError, tolerance = tolerance, passed = passed });
                    report.maxError = Mathf.Max(report.maxError, maxError);
                }

            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsyncCompilation;
                Shader.SetGlobalVector("_WorldSpaceCameraPos", oldCamera);
                Shader.SetGlobalVector("_EndfieldNativeSurfaceSampling", oldActorSampling);
                Shader.SetGlobalVector("_EndfieldNativeMipBias", oldCameraBias);
                Shader.SetGlobalVector("_GlobalMipBias", oldUrpBias);
                Shader.SetGlobalVector("_MainLightPosition", oldMainPosition);
                Shader.SetGlobalColor("_MainLightColor", oldMainColor);
                GL.sRGBWrite = oldSrgbWrite;
                RenderTexture.active = oldTarget;
                command.Release();
                target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(readback);
                Object.DestroyImmediate(white); Object.DestroyImmediate(dye);
                Object.DestroyImmediate(mesh); Object.DestroyImmediate(material);
            }

            void SetActorBias(CommandBuffer cmd, Vector4 actor, Vector4 camera, float urp)
            {
                Shader.SetGlobalVector("_EndfieldNativeSurfaceSampling", actor);
                Shader.SetGlobalVector("_EndfieldNativeMipBias", camera);
                Shader.SetGlobalVector("_GlobalMipBias", new Vector4(urp, 0, 0, 0));
                cmd.SetGlobalVector("_EndfieldNativeSurfaceSampling", actor);
                cmd.SetGlobalVector("_EndfieldNativeMipBias", camera);
                cmd.SetGlobalVector("_GlobalMipBias", new Vector4(urp, 0, 0, 0));
            }

            void Configure(Material targetMaterial, Texture2D baseTexture, Texture2D dyeTexture)
            {
                targetMaterial.SetTexture("_BaseMap", baseTexture);
                targetMaterial.SetTexture("_FurDirMap", white);
                targetMaterial.SetTexture("_FurMap", white);
                targetMaterial.SetTexture("_FurDyeMap", dyeTexture);
                targetMaterial.SetFloat("_MaterialType", 1);
                targetMaterial.SetFloat("_NativeIllumination", 0);
                targetMaterial.SetFloat("_Surface", 1);
                targetMaterial.SetFloat("_RenderStateMode", 1);
                targetMaterial.SetFloat("_ZWrite", 0);
                targetMaterial.SetFloat("_Cull", (float)CullMode.Off);
                targetMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
                targetMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
                targetMaterial.SetFloat("_DstBlend", (float)BlendMode.Zero);
                targetMaterial.SetFloat("_AlphaSrcBlend", (float)BlendMode.One);
                targetMaterial.SetFloat("_AlphaDstBlend", (float)BlendMode.Zero);
                targetMaterial.SetFloat("_DebugMode", 1);
                targetMaterial.SetFloat("_UsePackedMap", 0);
                targetMaterial.SetFloat("_UseDiffRamp", 0);
                targetMaterial.SetFloat("_UseSpecRamp", 0);
                targetMaterial.SetFloat("_Metallic", 0);
                targetMaterial.SetFloat("_Roughness", 1);
                targetMaterial.SetFloat("_OcclusionStrength", 0);
                targetMaterial.SetFloat("_ReceiveShadows", 0);
                targetMaterial.SetFloat("_AlphaClip", 0);
                targetMaterial.SetFloat("_ForwardAlphaClip", 0);
                targetMaterial.SetFloat("_FurAO", 1);
                targetMaterial.SetFloat("_FurDirMapEnable", 0);
                targetMaterial.SetFloat("_FurLengthIntensity", 0);
                targetMaterial.SetFloat("_FurGravityStrength", 0);
                targetMaterial.SetFloat("_FurFlowBaseStrength", 0);
                targetMaterial.SetFloat("_FurCutoffStart", .05f);
                targetMaterial.SetFloat("_FurCutoffEnd", .525f);
                targetMaterial.SetFloat("_FurEdgeFade", .475f);
                targetMaterial.SetFloat("_FurTTIntensity", 0);
                targetMaterial.SetFloat("_FurSharpen", 0);
                targetMaterial.SetFloat("_BackFaceNormalFlip", 0);
                targetMaterial.SetFloat("_UseBumpMap", 0);
                targetMaterial.SetFloat("_UseSpecBumpMap", 0);
                targetMaterial.SetFloat("_DirectIntensity", 0);
                targetMaterial.SetFloat("_IndirectIntensity", 0);
                targetMaterial.SetFloat("_ExternalSelfShadow", 0);
                targetMaterial.SetFloat("_ExternalScreenRim", 0);
                targetMaterial.SetFloat("_ExternalHairShadow", 0);
                targetMaterial.SetFloat("_ExternalGI", 0);
                targetMaterial.SetFloat("_EnableCharacterVFX", 0);
                targetMaterial.SetFloat("_UseCharacterFur", 1);
                targetMaterial.EnableKeyword(FurKeyword);
                targetMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                targetMaterial.DisableKeyword(DyeKeyword);
                targetMaterial.DisableKeyword("_STROKE_ON");
                targetMaterial.DisableKeyword("_SPECULAR_LINE");
                targetMaterial.DisableKeyword("_EMOTION_MAP");
                targetMaterial.DisableKeyword("_HIGHLIGHT_MAP");
                targetMaterial.DisableKeyword("_CHARACTER_VFX_SPECIAL");
                targetMaterial.DisableKeyword("_CLEARCOAT");
                targetMaterial.DisableKeyword("_SILK_STOCKINGS");
            }

            void ConfigureMaterial(Material targetMaterial, Fixture fixture, bool enabled, float intensity)
            {
                targetMaterial.SetFloat("_FurDyeEnable", enabled ? 1 : 0);
                targetMaterial.SetFloat("_FurDyeIntensity", intensity);
                targetMaterial.SetVector("_FurDyeMap_ST", new Vector4(fixture.dyeST[0],fixture.dyeST[1],fixture.dyeST[2],fixture.dyeST[3]));
                targetMaterial.SetVector("_BaseMap_ST", new Vector4(fixture.baseST[0],fixture.baseST[1],fixture.baseST[2],fixture.baseST[3]));
                targetMaterial.SetColor("_BaseColor", new Color(fixture.albedoBeforeLayerTint[0],fixture.albedoBeforeLayerTint[1],
                    fixture.albedoBeforeLayerTint[2],fixture.sourceAlpha));
                targetMaterial.SetFloat("_FurColorEnable", 1);
                targetMaterial.SetColor("_FurColor", new Color(2*fixture.layerTintFactor[0]-1,
                    2*fixture.layerTintFactor[1]-1,2*fixture.layerTintFactor[2]-1,1));
                if (enabled) targetMaterial.EnableKeyword(DyeKeyword);
                else targetMaterial.DisableKeyword(DyeKeyword);
            }

            void SetMeshBaseUV(Mesh testMesh, Fixture fixture)
            {
                float x = RawCoordinate(fixture.baseUV[0], fixture.baseST[0], fixture.baseST[2]);
                float y = RawCoordinate(fixture.baseUV[1], fixture.baseST[1], fixture.baseST[3]);
                SetMeshUV(testMesh, new Vector2(x, y), 1);
            }

            Vector4 Draw(CommandBuffer cmd, Material drawMaterial, Mesh drawMesh, int forwardPass,
                RenderTexture renderTarget, Texture2D cpuReadback, Shader targetShader, string label)
            {
                CheckShaderErrors(targetShader, "before " + label);
                cmd.Clear();
                cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                cmd.SetGlobalVector("_WorldSpaceCameraPos", new Vector4(0, 0, 2, 1));
                cmd.SetGlobalVector("_MainLightPosition", new Vector4(0, 0, 1, 0));
                cmd.SetGlobalColor("_MainLightColor", Color.white);
                cmd.SetRenderTarget(renderTarget);
                cmd.SetViewport(new Rect(0, 0, renderTarget.width, renderTarget.height));
                cmd.ClearRenderTarget(true, true, Color.magenta, 1);
                // Fixtures are original CB values, not authored gamma Color
                // properties. Bypass only test color serialization, leaving
                // the production property types and import path unchanged.
                var rawColors = new MaterialPropertyBlock();
                rawColors.SetVector("_BaseColor",drawMaterial.GetVector("_BaseColor"));
                rawColors.SetVector("_FurColor",drawMaterial.GetVector("_FurColor"));
                cmd.DrawMesh(drawMesh, Matrix4x4.identity, drawMaterial, 0, forwardPass,rawColors);
                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = renderTarget;
                cpuReadback.ReadPixels(new Rect(0, 0, renderTarget.width, renderTarget.height), 0, 0);
                cpuReadback.Apply(false, false);
                CheckShaderErrors(targetShader, "after " + label);
                return cpuReadback.GetPixel(renderTarget.width / 2, renderTarget.height / 2);
            }

            void CheckShaderErrors(Shader targetShader, string context)
            {
                var errors = ShaderUtil.GetShaderMessages(targetShader);
                foreach (var message in errors)
                    Need(message.severity.ToString() != "Error",
                        context + " shader error " + message.file + ":" + message.line + " " + message.message);
            }

            void Need(bool value, string message)
            {
                if (!value) throw new InvalidDataException(message);
            }
        }

        static void SetDyeTexel(Texture2D texture, float[] value)
        {
            texture.SetPixel(0,0,new Color(value[0],value[1],value[2],.91f));
            texture.Apply(false,false);
        }

        static float RawCoordinate(float value, float scale, float offset)
        {
            return scale == 0 ? 0 : (value - offset) / scale;
        }

        static Vector4 V(float[] value, float alpha)
            => new Vector4(value[0], value[1], value[2], alpha);

        static float[] SourceDye(Fixture fixture, Color dye, float intensity)
        {
            var result = new float[3];
            float[] baseColor = fixture.albedoBeforeLayerTint;
            float[] tint = fixture.layerTintFactor;
            float[] dyeColor = { dye.r, dye.g, dye.b };
            for (int channel = 0; channel < 3; channel++)
            {
                float tinted = baseColor[channel] * tint[channel];
                float inverseBase = 1 - baseColor[channel] * tint[channel];
                float delta = 1 - inverseBase * (1 - dyeColor[channel]) - tinted;
                result[channel] = tinted + intensity * delta;
            }
            return result;
        }

        static Mesh CreateFullscreenMesh()
        {
            var mesh = new Mesh { name = "Transient Endfield Fur Dye Forward triangle", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(3, -1, 0), new Vector3(-1, 3, 0) };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
            mesh.UploadMeshData(false);
            return mesh;
        }

        static void SetMeshUV(Mesh mesh, Vector2 uv, float layer)
            => SetMeshUVs(mesh, new[] { uv, uv, uv }, layer);

        static void SetMeshUVs(Mesh mesh, Vector2[] uv, float layer = 1)
        {
            mesh.SetUVs(0, new List<Vector2>(uv));
            mesh.SetUVs(1, new List<Vector2> { new Vector2(layer, layer), new Vector2(layer, layer), new Vector2(layer, layer) });
        }

        static void Need(bool value, string message)
        {
            if (!value) throw new InvalidDataException(message);
        }
    }
}
