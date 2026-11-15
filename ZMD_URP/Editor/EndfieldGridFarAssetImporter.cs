using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>Imports locally recovered GridFar inputs; source game assets are never part of the UPM.</summary>
    public static class EndfieldGridFarAssetImporter
    {
        public const string ShaderName = "HoShader/Endfield/URP/GridFar";
        public const string MeshSha256 = "F1E31FA8C4EE4B710BDB384FC0A75D3ECC1688BA7D46A607C2E0BB6F3F928A8C";
        public const string TextureSha256 = "8BAC75798191D32946F9467D8C3B4BE46A2A83E6D6E25F75DAFB84E35D2352DC";

#pragma warning disable 0649
        [Serializable] sealed class MeshInput
        {
            public int m_VertexCount;
            public float[] positions, normals, colors, uv0, uv1;
            public int[] indices;
            public SubMeshInput[] submeshes;
        }
        [Serializable] sealed class SubMeshInput
        {
            public int firstByte, indexCount, topology, baseVertex, firstVertex, vertexCount;
        }
#pragma warning restore 0649

        public sealed class Assets
        {
            public Mesh mesh;
            public Texture2D texture;
            public Material material;
            public string meshAssetPath, textureAssetPath, materialAssetPath;
        }

        public static Assets Import(string meshJsonPath, string textureBytesPath, string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) || !assetFolder.StartsWith("Assets/", StringComparison.Ordinal)
                || assetFolder.Contains("..") || assetFolder.Contains("\\"))
                throw new ArgumentException("Recovered assets must remain in an isolated project's Assets/ folder.", nameof(assetFolder));
            VerifySha256(meshJsonPath, MeshSha256);
            VerifySha256(textureBytesPath, TextureSha256);
            var input = JsonUtility.FromJson<MeshInput>(File.ReadAllText(meshJsonPath));
            ValidateMesh(input);
            byte[] textureBytes = File.ReadAllBytes(textureBytesPath);
            if (textureBytes.Length != 21872) throw new InvalidDataException("GridFar BC7 mip payload length changed.");
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Import the GridFar package shader before recovering the local assets.");
            EnsureFolder(assetFolder);

            string meshPath = assetFolder + "/S_GridFar.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "S_GridFar" };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt16;
            mesh.vertices = Vectors3(input.positions);
            mesh.normals = Vectors3(input.normals);
            mesh.uv = Vectors2(input.uv0);
            mesh.SetUVs(1, new List<Vector3>(Vectors3(input.uv1)));
            // Serialized mesh has no COLOR. The live stride-zero COLOR value was not
            // captured; white is the explicit ordinary-mesh default, not a parity claim.
            var colors = new Color32[input.m_VertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = colors;
            mesh.SetIndices(input.indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(30, 15, 30));
            EditorUtility.SetDirty(mesh);

            string texturePath = assetFolder + "/T_GridLineFar.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                texture = new Texture2D(128, 128, TextureFormat.BC7, true, false) { name = "T_GridLineFar" };
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            if (texture.width != 128 || texture.height != 128 || texture.format != TextureFormat.BC7
                || texture.mipmapCount != 8 || !texture.isDataSRGB)
                throw new InvalidDataException("Existing GridFar texture does not match BC7 sRGB 128x128/8 mips.");
            texture.LoadRawTextureData(textureBytes);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 1;
            texture.mipMapBias = 0;
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);

            string materialPath = assetFolder + "/M_GridFar.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "M_GridFar" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.SetTexture("_MainTex", texture);
            material.SetTextureScale("_MainTex", Vector2.one);
            material.SetTextureOffset("_MainTex", Vector2.zero);
            // Actual draw102 material CB, already linear; serialized 0.509434 is sRGB.
            material.SetColor("_TintColor", new Color(.22287723422050476f, .22287723422050476f, .22287723422050476f, .6000000238418579f));
            Set(material, "_TintColorIntensity", 1); Set(material, "_TintColorAlpha", 1);
            Set(material, "_GridLineWidth", 1.5f); Set(material, "_AlphaClipThreshold", .049f);
            Set(material, "_UseMainTexAsAlpha", 1); Set(material, "_DisableVertColor", 0);
            Set(material, "_UseNearCameraFade", 1);
            Set(material, "_NearCameraFadeDistanceStart", 2); Set(material, "_NearCameraFadeDistanceEnd", 3);
            Set(material, "_NearCameraFadeDistanceStart2", 120); Set(material, "_NearCameraFadeDistanceEnd2", 100);
            Set(material, "_ExpThreshold", 1); Set(material, "_ExpIntensity", 0);
            material.renderQueue = 2950;
            material.enableInstancing = true;
            material.doubleSidedGI = false;
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(texture);
            AssetDatabase.SaveAssetIfDirty(material);
            return new Assets { mesh = mesh, texture = texture, material = material,
                meshAssetPath = meshPath, textureAssetPath = texturePath, materialAssetPath = materialPath };
        }

        public static void VerifySha256(string path, string expected)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Recovered GridFar evidence is required.", path);
            string actual;
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path))
                actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Recovered GridFar input hash changed: " + path);
        }

        static void ValidateMesh(MeshInput input)
        {
            if (input == null || input.m_VertexCount != 1012 || input.positions?.Length != 3036
                || input.normals?.Length != 3036 || input.uv0?.Length != 2024 || input.uv1?.Length != 3036
                || input.indices?.Length != 1518 || input.submeshes?.Length != 1
                || (input.colors != null && input.colors.Length != 0))
                throw new InvalidDataException("GridFar source mesh channels/coverage changed.");
            var submesh = input.submeshes[0];
            if (submesh == null || submesh.firstByte != 0 || submesh.indexCount != 1518 || submesh.topology != 0
                || submesh.baseVertex != 0 || submesh.firstVertex != 0 || submesh.vertexCount != 1012)
                throw new InvalidDataException("GridFar source submesh changed.");
            foreach (int index in input.indices)
                if (index < 0 || index >= input.m_VertexCount) throw new InvalidDataException("GridFar index is out of range.");
        }

        static Vector3[] Vectors3(float[] values)
        {
            var result = new Vector3[values.Length / 3];
            for (int i = 0; i < result.Length; i++) result[i] = new Vector3(values[i * 3], values[i * 3 + 1], values[i * 3 + 2]);
            return result;
        }
        static Vector2[] Vectors2(float[] values)
        {
            var result = new Vector2[values.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            return result;
        }
        static void Set(Material material, string name, float value) { material.SetFloat(name, value); }
        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int slash = folder.LastIndexOf('/');
            EnsureFolder(folder.Substring(0, slash));
            AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
        }
    }
}
