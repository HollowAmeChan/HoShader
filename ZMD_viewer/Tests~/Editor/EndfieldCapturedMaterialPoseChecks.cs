using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldCapturedMaterialPoseChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";

        [Serializable] sealed class CaptureSet { public string schema; public Character[] characters; }
        [Serializable] sealed class Character
        {
            public string characterId, sourceMeshManifest;
            public CaptureCamera camera;
            public CapturedRenderer[] renderers;
        }
        [Serializable] sealed class CaptureCamera
        {
            public float[] sourcePosition, sourceForward, sourceUp;
            public float verticalFovDegrees, aspect, near, far;
            public int width, height;
        }
        [Serializable] sealed class CapturedRenderer
        {
            public string sourceMeshName, sourceCab, sourcePathId;
            public int vertexCount, indexCount, draw, boneCount, influenceCount;
            public float[] sourceObjectToWorldColumns, skinRows;
            public CaptureSkinStream captureSkinStream;
        }
        [Serializable] sealed class CaptureSkinStream
        {
            public string path, layout, sha256;
            public int byteOffset, byteLength, stride;
        }
        [Serializable] sealed class MeshSet { public string schema; public SourceMesh[] meshes; }
        [Serializable] sealed class SourceMesh
        {
            public string name, cab, pathId;
            public int vertexCount;
            public Payload positions, normals, packed, tangents, indices;
            public UvChannel[] uv;
        }
        [Serializable] sealed class Payload { public string path, sha256; public int count, components, bytes; }
        [Serializable] sealed class UvChannel { public int index; public Payload payload; }

        public static void RunBatch()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                string manifest = Environment.GetEnvironmentVariable("ENDFIELD_CAPTURED_MATERIAL_POSES");
                if (string.IsNullOrWhiteSpace(manifest)) throw new ArgumentException("Set ENDFIELD_CAPTURED_MATERIAL_POSES.");
                var captures = JsonUtility.FromJson<CaptureSet>(File.ReadAllText(manifest));
                if (captures?.schema != "endfield-captured-material-poses-v1" || captures.characters == null)
                    throw new InvalidDataException("Invalid captured-pose manifest.");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                string output = "TestResults/CapturedMaterialPose";
                Directory.CreateDirectory(output);
                foreach (var capture in captures.characters)
                {
                    var actor = viewer.characters.Single(entry => entry?.definition?.characterId == capture.characterId);
                    foreach (var entry in viewer.characters)
                        if (entry?.root != null) entry.root.SetActive(entry == actor);
                    var publisher = actor.root.GetComponent<EndfieldPunctualPublisher>();
                    if (publisher == null) throw new InvalidDataException("Capture lighting is not installed for " + capture.characterId);
                    var camera = actor.controls.previewCamera;
                    var sourceCamera = capture.camera;
                    var sourceToWorld = publisher.sourceToWorld;
                    Vector3 center = sourceToWorld.MultiplyPoint3x4(Vector(sourceCamera.sourcePosition));
                    Vector3 forward = sourceToWorld.MultiplyVector(Vector(sourceCamera.sourceForward));
                    Vector3 up = sourceToWorld.MultiplyVector(Vector(sourceCamera.sourceUp));
                    camera.transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward, up));
                    camera.fieldOfView = sourceCamera.verticalFovDegrees;
                    camera.aspect = sourceCamera.aspect;
                    camera.nearClipPlane = sourceCamera.near;
                    camera.farClipPlane = sourceCamera.far;
                    camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                    int width = sourceCamera.width, height = sourceCamera.height;
                    string prefix = Path.Combine(output, capture.characterId);
                    Render(camera, width, height);
                    var before = Render(camera, width, height, prefix + "-saved-pose.png");

                    var source = JsonUtility.FromJson<MeshSet>(File.ReadAllText(capture.sourceMeshManifest));
                    if (source?.schema != "endfield-original-mesh-streams-v1")
                        throw new InvalidDataException("Invalid source mesh manifest.");
                    var hair = capture.renderers.Single(record => record.sourceMeshName.Contains("_hair_01_"));
                    var hairRenderer = actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .Single(renderer => renderer.name == hair.sourceMeshName);
                    var hairSource = source.meshes.Single(record => record.cab == hair.sourceCab
                        && record.pathId == hair.sourcePathId && record.name == hair.sourceMeshName);
                    var savedMesh = hairRenderer.sharedMesh;
                    var savedBones = hairRenderer.bones;
                    var savedRoot = hairRenderer.rootBone;
                    var savedBounds = hairRenderer.localBounds;
                    var frozen = RebuildFrozenMesh(hair, hairSource, hairRenderer.transform.worldToLocalMatrix * sourceToWorld);
                    try
                    {
                        hairRenderer.sharedMesh = frozen;
                        hairRenderer.bones = new[] { hairRenderer.transform };
                        hairRenderer.rootBone = hairRenderer.transform;
                        hairRenderer.localBounds = frozen.bounds;
                        var after = Render(camera, width, height, prefix + "-captured-hair-pose.png");
                        int changed = 0;
                        for (int i = 0; i < before.Length; i++)
                        {
                            Color delta = before[i] - after[i];
                            if (!float.IsFinite(delta.r + delta.g + delta.b))
                                throw new InvalidDataException("Nonfinite color in captured pose render.");
                            if (Mathf.Abs(delta.r) + Mathf.Abs(delta.g) + Mathf.Abs(delta.b) > .001f) changed++;
                        }
                        if (changed == 0) throw new InvalidDataException("Frozen hair does not affect the render.");
                        Debug.Log("CAPTURED_HAIR_POSE_GPU_OK " + capture.characterId + " draw=" + hair.draw
                            + " vertices=" + hair.vertexCount + " pixels=" + changed);
                    }
                    finally
                    {
                        hairRenderer.sharedMesh = savedMesh;
                        hairRenderer.bones = savedBones;
                        hairRenderer.rootBone = savedRoot;
                        hairRenderer.localBounds = savedBounds;
                        Object.DestroyImmediate(frozen);
                    }
                }
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        static Mesh RebuildFrozenMesh(CapturedRenderer capture, SourceMesh source, Matrix4x4 previewToRenderer)
        {
            byte[] positions = Read(source.positions), normals = Read(source.normals), indices = Read(source.indices);
            byte[] tangents = source.packed?.bytes > 0 ? Read(source.packed) : Read(source.tangents);
            var stream = capture.captureSkinStream;
            byte[] skin = ReadWindow(stream.path, stream.byteOffset, stream.byteLength, stream.sha256);
            if (source.vertexCount != capture.vertexCount || capture.skinRows.Length != 12 * capture.boneCount
                || indices.Length != capture.indexCount * 4 || skin.Length != capture.vertexCount * stream.stride
                || capture.influenceCount != 4 || stream.layout != "unorm16x4_uint8x4" || stream.stride != 12)
                throw new InvalidDataException("The frozen hair probe requires the audited four-influence source layout.");
            Matrix4x4 toLocal = previewToRenderer * Matrix(capture.sourceObjectToWorldColumns);
            var boneRows = new Matrix4x4[capture.boneCount];
            for (int bone = 0; bone < boneRows.Length; bone++)
            {
                Matrix4x4 value = Matrix4x4.identity;
                for (int row = 0; row < 3; row++)
                    for (int column = 0; column < 4; column++)
                        value[row, column] = capture.skinRows[bone * 12 + row * 4 + column];
                boneRows[bone] = toLocal * value;
            }
            var vertices = new Vector3[capture.vertexCount];
            var normal = new Vector3[vertices.Length];
            var tangent = new Vector4[vertices.Length];
            var weights = new BoneWeight[vertices.Length];
            for (int vertex = 0; vertex < vertices.Length; vertex++)
            {
                Vector3 position = ReadVector(positions, vertex * 12);
                Vector3 direction = ReadVector(normals, vertex * 12);
                Vector4 t = source.packed?.bytes > 0 ? DecodeTangent(BitConverter.ToUInt32(tangents, vertex * 4))
                    : new Vector4(F(tangents, vertex * 16), F(tangents, vertex * 16 + 4),
                        F(tangents, vertex * 16 + 8), F(tangents, vertex * 16 + 12));
                Vector3 transformedTangent = Vector3.zero;
                int offset = vertex * stream.stride;
                for (int i = 0; i < 4; i++)
                {
                    float weight = BitConverter.ToUInt16(skin, offset + i * 2) / 65535f;
                    if (weight == 0) continue;
                    var affine = boneRows[skin[offset + 8 + i]];
                    vertices[vertex] += affine.MultiplyPoint3x4(position) * weight;
                    normal[vertex] += affine.MultiplyVector(direction) * weight;
                    transformedTangent += affine.MultiplyVector(t) * weight;
                }
                normal[vertex].Normalize();
                transformedTangent.Normalize();
                tangent[vertex] = new Vector4(transformedTangent.x, transformedTangent.y, transformedTangent.z, t.w);
                weights[vertex] = new BoneWeight { weight0 = 1, boneIndex0 = 0 };
            }
            int[] triangles = new int[capture.indexCount];
            Buffer.BlockCopy(indices, 0, triangles, 0, indices.Length);
            if (toLocal.determinant < 0)
                for (int i = 0; i < triangles.Length; i += 3) (triangles[i], triangles[i + 2]) = (triangles[i + 2], triangles[i]);
            var result = new Mesh { name = capture.sourceMeshName + " captured pose", indexFormat = IndexFormat.UInt32 };
            result.vertices = vertices;
            result.normals = normal;
            result.tangents = tangent;
            result.triangles = triangles;
            result.bindposes = new[] { Matrix4x4.identity };
            result.boneWeights = weights;
            foreach (var channel in source.uv)
            {
                byte[] data = Read(channel.payload);
                int dim = channel.payload.components;
                var values = new Vector4[vertices.Length];
                for (int i = 0; i < values.Length; i++)
                    for (int c = 0; c < dim; c++) values[i][c] = F(data, (i * dim + c) * 4);
                if (dim == 2) result.SetUVs(channel.index, values.Select(value => (Vector2)value).ToArray());
                else if (dim == 3) result.SetUVs(channel.index, values.Select(value => (Vector3)value).ToArray());
                else result.SetUVs(channel.index, values);
            }
            result.RecalculateBounds();
            return result;
        }

        static Vector4 DecodeTangent(uint bits)
        {
            if ((bits & 0x40000000u) == 0) throw new InvalidDataException("Expected packed tangent frame.");
            float Signed(uint value)
            {
                int component = (int)(value & 1023);
                return (component >= 512 ? component - 1024 : component) / 511f;
            }
            float x = Signed(bits), y = Signed(bits >> 10), angle = Signed(bits >> 20);
            float z = 1 - Mathf.Abs(x) - Mathf.Abs(y);
            var n = new Vector3(z < 0 ? (1 - Mathf.Abs(y)) * Mathf.Sign(x) : x,
                z < 0 ? (1 - Mathf.Abs(x)) * Mathf.Sign(y) : y, z).normalized;
            var r = new Vector3(n.y - n.z, n.z - n.x, n.x - n.y);
            r = (r - Vector3.Dot(r, n) * Vector3.one).normalized;
            Vector3 p = Vector3.Cross(n, r).normalized;
            float cosine = 1 - 2 * Mathf.Abs(angle);
            float sine = (1 - Mathf.Abs(cosine)) * Mathf.Sign(angle);
            Vector3 t = (cosine * r + sine * p).normalized;
            return new Vector4(t.x, t.y, t.z, (bits >> 31) != 0 ? 1 : -1);
        }

        static Color[] Render(Camera camera, int width, int height, string file = null)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var image = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                var pixels = image.GetPixels();
                if (file != null)
                {
                    var preview = new Texture2D(width, height, TextureFormat.RGB24, false);
                    try
                    {
                        preview.SetPixels(pixels.Select(pixel => (pixel / (1 + Mathf.Max(0, pixel.maxColorComponent))).gamma).ToArray());
                        preview.Apply();
                        File.WriteAllBytes(file, preview.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(preview); }
                }
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }

        static float F(byte[] data, int offset) => BitConverter.ToSingle(data, offset);
        static Vector3 ReadVector(byte[] data, int offset) => new Vector3(F(data, offset), F(data, offset + 4), F(data, offset + 8));
        static Vector3 Vector(float[] value) => new Vector3(value[0], value[1], value[2]);
        static Matrix4x4 Matrix(float[] columns)
        {
            var result = new Matrix4x4();
            for (int i = 0; i < 16; i++) result[i] = columns[i];
            return result;
        }
        static byte[] Read(Payload payload) => ReadWindow(payload.path, 0, payload.bytes, payload.sha256);
        static byte[] ReadWindow(string path, int offset, int count, string sha256)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            reader.BaseStream.Position = offset;
            byte[] data = reader.ReadBytes(count);
            using var sha = SHA256.Create();
            string actual = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            if (data.Length != count || !actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Captured input hash differs: " + path + " offset " + offset);
            return data;
        }
    }
}
