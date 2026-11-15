using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HoShader.ZMD.Tests
{
    /// <summary>Adds original GridFar geometry to the existing authored-rest preview only.</summary>
    public static class EndfieldGridFarStageIntegration
    {
        public const string SourceDirectory = "Tests~/ZMD_URP/Research/StagePatternContributionV1_20261115/GridFarSource-v1";
        const string SourceSha256 = "0546A272839668D15B824BC055EF8FB0C2BE28185C8F01307C8906DBFC328416";
        const string IdentitySha256 = "0A8A87914ED58DA4FE9EBEFF6253944F2D841EEF82BF24498F9EA16003D79491";
        const string ObjectName = "Endfield original GridFar";

        [Serializable] sealed class Report
        {
            public string schema = "endfield-formal-preview-gridfar-v1";
            public string source, sourceSha256, identityEvidence, identitySha256;
            public string meshSourceSha256, textureSourceSha256, meshAsset, textureAsset, materialAsset;
            public string sourceHierarchy = "CharInfoChar/GridDeco/Far";
            public string sourcePass = "HGRP/Effect/VFXDsWrite ForwardOnly; nativeEntry11/parameterEntry5; VS 211d6042508ea6b7; PS 45cb546505b973ea";
            public string qualification = "Ordinary URP color-path reconstruction from original draw102, not native MRT/MV/TAA parity. Source mesh matches captured position/UV/index values; normals differ only by serialized negative zero. Source texture descriptor agrees with capture; live texel equality was not captured. Missing source mesh COLOR is explicitly white; live stride-zero COLOR was not saved. Sampler uses bilinear repeat/bias0/aniso1. No captured (-300,+300,-300) stage offset is applied.";
            public int vertices, indices, textureBytes = 21872, mips = 8, renderQueue = 2950;
            public Vector3 sourceLocalPosition, previewPosition;
            public Quaternion sourceLocalRotation, previewRotation;
            public Vector4 linearTint;
            public float[] sourceToPreview;
        }

        public static GameObject Configure(Matrix4x4 sourceToPreview, string generated, string results)
        {
            ValidateFrame(sourceToPreview);
            string repository = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string source = Path.Combine(repository, SourceDirectory);
            string manifest = Path.Combine(source, "gridfar-source-v1.json");
            string identity = Path.Combine(Path.GetDirectoryName(source), "draw102-original-identity-closure-v1.json");
            EndfieldGridFarAssetImporter.VerifySha256(manifest, SourceSha256);
            EndfieldGridFarAssetImporter.VerifySha256(identity, IdentitySha256);
            var assets = EndfieldGridFarAssetImporter.Import(Path.Combine(source, "S_GridFar.mesh.json"),
                Path.Combine(source, "T_GridLineFar.texture.bytes"), generated + "/GridFar");

            var scene = SceneManager.GetActiveScene();
            var existing = scene.GetRootGameObjects().Where(x => x.name == ObjectName).ToArray();
            if (existing.Length > 1) throw new InvalidOperationException("Multiple formal GridFar roots found; refusing to choose or delete scene objects.");
            var root = existing.Length == 1 ? existing[0] : new GameObject(ObjectName);
            if (root.transform.childCount != 0) throw new InvalidOperationException("Formal GridFar root unexpectedly contains other scene objects.");
            var localPosition = new Vector3(-10.53f, 1.4f, -13.4f);
            var localRotation = new Quaternion(0, .3007058f, 0, .95371693f);
            Matrix4x4 world = sourceToPreview * Matrix4x4.TRS(localPosition, localRotation, Vector3.one);
            root.transform.SetPositionAndRotation(world.GetColumn(3), world.rotation);
            root.transform.localScale = Vector3.one;
            var filter = root.GetComponent<MeshFilter>();
            if (filter == null) filter = root.AddComponent<MeshFilter>();
            var renderer = root.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = root.AddComponent<MeshRenderer>();
            filter.sharedMesh = assets.mesh;
            renderer.sharedMaterial = assets.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled = true;
            EditorUtility.SetDirty(root);
            if (!string.IsNullOrEmpty(results))
            {
                Directory.CreateDirectory(results);
                var report = new Report { source = manifest, sourceSha256 = SourceSha256,
                    identityEvidence = identity, identitySha256 = IdentitySha256,
                    meshSourceSha256 = EndfieldGridFarAssetImporter.MeshSha256,
                    textureSourceSha256 = EndfieldGridFarAssetImporter.TextureSha256,
                    meshAsset = assets.meshAssetPath, textureAsset = assets.textureAssetPath, materialAsset = assets.materialAssetPath,
                    vertices = assets.mesh.vertexCount, indices = (int)assets.mesh.GetIndexCount(0),
                    sourceLocalPosition = localPosition, sourceLocalRotation = localRotation,
                    previewPosition = root.transform.position, previewRotation = root.transform.rotation,
                    linearTint = assets.material.GetColor("_TintColor"), sourceToPreview = Array(sourceToPreview) };
                File.WriteAllText(Path.Combine(results, "formal-gridfar-bindings.json"), JsonUtility.ToJson(report, true));
            }
            return root;
        }

        static void ValidateFrame(Matrix4x4 frame)
        {
            for (int i = 0; i < 16; i++)
                if (float.IsNaN(frame[i]) || float.IsInfinity(frame[i])) throw new ArgumentException("GridFar source frame is not finite.");
            var x = (Vector3)frame.GetColumn(0); var y = (Vector3)frame.GetColumn(1); var z = (Vector3)frame.GetColumn(2);
            if (Mathf.Abs(x.sqrMagnitude - 1) > 1e-4f || Mathf.Abs(y.sqrMagnitude - 1) > 1e-4f
                || Mathf.Abs(z.sqrMagnitude - 1) > 1e-4f || Mathf.Abs(Vector3.Dot(x, y)) > 1e-4f
                || Mathf.Abs(Vector3.Dot(x, z)) > 1e-4f || Mathf.Abs(Vector3.Dot(y, z)) > 1e-4f
                || Mathf.Abs(frame.determinant - 1) > 1e-4f)
                throw new ArgumentException("Use the authored-rest overview camera's rigid sourceToPreview frame for GridFar.");
        }
        static float[] Array(Matrix4x4 matrix)
        {
            var result = new float[16];
            for (int i = 0; i < 16; i++) result[i] = matrix[i];
            return result;
        }
    }
}
