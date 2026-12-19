using System;
using System.Runtime.InteropServices;
using HoUrpExtension.SurfaceBuffer;
using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.GeometryData;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.SubsurfaceScattering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class SkinHoFeatureChecks
{
    public static void Run()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(
            "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader");
        if (shader == null)
            throw new InvalidOperationException("Install Skin_URP before running this check.");

        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        AddFeature<HoGeometryDataRendererFeature>(rendererData);
        var geometry = AddFeature<HoGeometryBufferRendererFeature>(rendererData);
        geometry.SurfaceSettings.enabled = true;
        AddFeature<HoObjectBufferRendererFeature>(rendererData);
        var sss = AddFeature<HoSubsurfaceScatteringRendererFeature>(rendererData);
        sss.Settings.renderScale = HoSubsurfaceScatteringRenderScale.Full;
        sss.Settings.strength = 1;
        sss.Settings.profiles = new[] { new HoSubsurfaceScatteringProfileSettings
        {
            profileId = 17, diffusionColor = Color.white, diffusionRadius = 5,
            sourcePreserve = 0, transmissionStrength = 0
        } };
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        var oldPipeline = GraphicsSettings.defaultRenderPipeline;
        var oldQualityPipeline = QualitySettings.renderPipeline;

        var volumeObject = new GameObject("Skin SSS test volume");
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<HoGeometryDataVolume>().enable.Override(true);
        profile.Add<HoSurfaceBufferVolume>().enable.Override(true);
        profile.Add<HoObjectBufferVolume>().enable.Override(true);
        profile.Add<HoSubsurfaceScatteringVolume>().enable.Override(true);
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100;
        volume.sharedProfile = profile;

        var cameraObject = new GameObject("Skin Ho fixture camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.position = new Vector3(0, 0, -3);
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        var skin = new GameObject("Skin Ho fixture");
        var bone = new GameObject("Root bone");
        bone.transform.SetParent(skin.transform, false);
        var deformingBone = new GameObject("Stretch bone");
        deformingBone.transform.SetParent(bone.transform, false);
        deformingBone.transform.localScale = new Vector3(1.5f, 1, 1);
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-.65f,-.6f), new Vector3(-.65f,.6f), new Vector3(.65f,.6f), new Vector3(.65f,-.6f) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
            bindposes = new[] { Matrix4x4.identity }
        };
        var weight = new BoneWeight { boneIndex0 = 0, weight0 = 1 };
        mesh.boneWeights = new[] { weight, weight, weight, weight };
        var skinned = skin.AddComponent<SkinnedMeshRenderer>();
        skinned.sharedMesh = mesh;
        skinned.rootBone = bone.transform;
        skinned.bones = new[] { deformingBone.transform };
        skinned.updateWhenOffscreen = true;
        // The producer needs the Raw flag before Unity first allocates the skin output.
        HoGeometrySkinnedSource.Prepare(skinned);
        var material = new Material(shader);
        skinned.sharedMaterial = material;
        material.SetFloat("_Cull", 0);
        material.SetFloat("_MainLightStrength", 0);
        material.SetFloat("_IndirectStrength", 0);
        material.SetFloat("_SpecularStrength", 0);
        material.SetFloat("_HoSSSProfileId", 17);
        material.SetColor("_BaseColor", new Color(.7f, .25f, .15f));
        var owner = skin.AddComponent<HoObjectBufferGroup>();
        owner.parts.Add(new HoObjectBufferPartEntry
        {
            name = "Face", tags = HoObjectBufferPartTags.Face | HoObjectBufferPartTags.CharacterFull,
            includeChildren = false, renderers = new Object[] { skinned }
        });
        owner.Apply();

        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            CheckLegacySurfaceDeclaration(material);
            sss.SetActive(false);
            material.SetFloat("_HoSurfaceThickness", 1);
            Color disabled = Render(camera, target, readback);
            sss.SetActive(true);
            material.SetFloat("_HoSurfaceThickness", 0);
            Color zero = Render(camera, target, readback);
            material.SetFloat("_HoSurfaceThickness", 1);
            Color participating = Render(camera, target, readback);
            var status = HoSubsurfaceScatteringRuntimeDiagnostics.CurrentSnapshot;
            if (!status.Ready || Mathf.Abs(disabled.r - zero.r) > .01f || participating.r < zero.r + .05f)
                throw new InvalidOperationException($"SSS fixture {status.Stage}: {status.Reason}; "
                    + $"off={disabled}, zero={zero}, participating={participating}");

            material.SetFloat("_HoTesionEnabled", 1);
            material.SetVector("_HoTesionMaps", new Vector4(1, 0, 0, 0));
            material.SetColor("_HoTesionStretchColor", Color.blue);
            material.SetTexture("_HoTesionStretchBaseColor", Texture2D.whiteTexture);
            material.EnableKeyword("_HO_GD_TENSION");
            ShaderUtil.CompilePass(material, material.FindPass("HoGeometrySurfaceUnified"), true);
            ShaderUtil.CompilePass(material, material.FindPass("Forward"), true);
            var tension = skin.AddComponent<HoGeometryDataTension>();
            if (!tension.Prepare())
                throw new InvalidOperationException(tension.Status);
            Color stretched = Render(camera, target, readback);
            string tensionEvidence = CheckTensionBuffers(skinned, tension.VertexCount);
            Debug.Log("SKIN_HO_TENSION_READBACK " + tensionEvidence);
            if (tension.ProductionCount < 1 || stretched.b < participating.b + .05f || stretched.r >= participating.r)
                throw new InvalidOperationException($"Tension fixture {tension.Status}; "
                    + $"produced={tension.ProductionCount}, plain={participating}, stretched={stretched}; {tensionEvidence}");
            tension.enabled = false;
            Color fallback = Render(camera, target, readback);
            if (Mathf.Abs(participating.r - fallback.r) > .02f || Mathf.Abs(participating.b - fallback.b) > .02f)
                throw new InvalidOperationException($"Disabled component did not restore original albedo: {fallback}");
            Debug.Log($"SKIN_HO_FEATURES_OK {SystemInfo.graphicsDeviceType} "
                + $"SSS off={disabled} zero={zero} participating={participating} Tension={stretched}");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = oldPipeline;
            QualitySettings.renderPipeline = oldQualityPipeline;
            Object.DestroyImmediate(skin);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(volumeObject);
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pipeline);
            foreach (var feature in rendererData.rendererFeatures)
                Object.DestroyImmediate(feature);
            Object.DestroyImmediate(rendererData);
        }
    }

    private static void CheckLegacySurfaceDeclaration(Material material)
    {
        const string legacy = "HoSurfaceBuffer";
        const string unified = "HoGeometrySurfaceUnified";
        const string coverage = "HoGeometryCoverage";
        if (material.FindPass("HO_SURFACE_BUFFER") >= 0)
            throw new InvalidOperationException("The independent numeric shader pass has not retired.");

        material.SetShaderPassEnabled(legacy, false);
        HoGeometryMaterialPasses.Synchronize(material);
        if (material.GetShaderPassEnabled(legacy) || material.GetShaderPassEnabled(unified)
            || !material.GetShaderPassEnabled(coverage))
            throw new InvalidOperationException("A saved legacy numeric opt-out must still permit explicit geometry coverage.");

        material.SetShaderPassEnabled(legacy, true);
        HoGeometryMaterialPasses.Synchronize(material);
        if (!material.GetShaderPassEnabled(unified) || material.GetShaderPassEnabled(coverage))
            throw new InvalidOperationException("An opaque material with numeric output enabled should use unified geometry.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TensionEntry
    {
        public uint offset;
        public uint count;
        public uint valid;
        public uint reserved;
    }

    private static string CheckTensionBuffers(SkinnedMeshRenderer renderer, int vertexCount)
    {
        uint identity = HoGeometryRendererBinding.GetManagedValue(renderer);
        int slot = (int)(identity >> 16);
        int globalCount = Shader.GetGlobalInt(HoTensionDataRegistry.CountId);
        float available = Shader.GetGlobalFloat(HoTensionDataRegistry.AvailableId);
        string binding = $"RSUV=0x{identity:X8}, slot={slot}, entries={HoTensionDataRegistry.EntryCount}, "
            + $"globalCount={globalCount}, available={available}";
        if (!HoTensionDataRegistry.TryGetBuffers(out var entries, out var values) || slot <= 0 || slot >= entries.count)
            throw new InvalidOperationException("Tension has no valid buffer slot: " + binding);

        var entry = new TensionEntry[1];
        entries.GetData(entry, 0, slot, entry.Length);
        var row = entry[0];
        string rowInfo = $"{binding}, row(valid={row.valid}, offset={row.offset}, count={row.count})";
        if (row.valid == 0 || row.count != vertexCount || (long)row.offset + row.count > values.count)
            throw new InvalidOperationException("Tension publishes an invalid vertex range: " + rowInfo);

        var vertices = new Vector4[vertexCount];
        values.GetData(vertices, 0, (int)row.offset, vertices.Length);
        foreach (var vertex in vertices)
        {
            if (!(vertex.x > 0.2f && vertex.x < 0.6f && vertex.y >= 0f && vertex.y < 0.01f && vertex.w >= 0.999f))
                throw new InvalidOperationException($"Expected each vertex to publish positive stretch: {vertex}. {rowInfo}");
        }
        return $"{rowInfo}, tension={string.Join(",", vertices)}";
    }

    private static T AddFeature<T>(UniversalRendererData data) where T : ScriptableRendererFeature
    {
        var feature = ScriptableObject.CreateInstance<T>();
        data.rendererFeatures.Add(feature);
        return feature;
    }

    private static Color Render(Camera camera, RenderTexture target, Texture2D readback)
    {
        RenderPipeline.SubmitRenderRequest(camera,
            new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        var previous = RenderTexture.active;
        try
        {
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(target.width / 2, target.height / 2, 1, 1), 0, 0);
            return readback.GetPixel(0, 0);
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }
}
