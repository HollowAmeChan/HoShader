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
    /// <summary>Replaces the two existing preview stage meshes/materials with recovered originals.</summary>
    public static class EndfieldOriginalStageIntegration
    {
        const string Dto = "D:/ZMD_unpack/work/live_capture_20261114/stage-ground-audit-061736/stage-consumer-dto.json";
        const string DtoSha = "2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6";
        const string FloorInput = "Tests~/ZMD_URP/Research/NativeMenuFloor_20261115/captured-input-v1/captured-floor-unity-input.json";
        const string FloorSha = "239BE41322E91CA22696B25A4332A805888F387DE0C0BD4A9E98B3A3EFEE3C5A";
        const string WallInput = "Tests~/ZMD_URP/Research/NativeMenuWallVertex_20261115/captured-unity-v1/captured-wall-unity-input.json";
        const string WallSha = "94B15125CFE510E15231E28F23EFCC3467D7236F3DB7AB0325E753EA669B64F6";
        const string Meshes = "Assets/EndfieldPreview/NativeStage061736/Meshes/";

#pragma warning disable 0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class TextureInput { public int width, height, mipCount; public bool sRGB; public FileId payload; }
        [Serializable] sealed class FloorRow { public int @event; public FileId[] pixelConstants; }
        [Serializable] sealed class FloorDocument { public string schema; public TextureInput[] textures; public FloorRow[] rows; }
        [Serializable] sealed class WallDocument { public string schema; public int textureWidth, textureHeight, textureMips; public bool textureSRGB; public FileId texture; public FileId[] vertexConstants, pixelConstants; }
        [Serializable] sealed class V3 { public float X, Y, Z; public Vector3 Value => new Vector3(X, Y, Z); }
        [Serializable] sealed class Q4 { public float X, Y, Z, W; public Quaternion Value => new Quaternion(X, Y, Z, W); }
        [Serializable] sealed class Trs { public V3 position, scale; public Q4 rotation; public Matrix4x4 Matrix => Matrix4x4.TRS(position.Value, rotation.Value, scale.Value); }
        [Serializable] sealed class Node { public string name; public Trs localTRS; }
        [Serializable] sealed class Hierarchy { public Trs meshParent; public Node[] nodes; }
        [Serializable] sealed class StageDocument { public string schema; public Hierarchy stageHierarchy; }
        [Serializable] sealed class MeshDocument { public int m_VertexCount; public float[] positions, uv0; public int[] indices; }
#pragma warning restore 0649
        [Serializable] sealed class Report
        {
            public string schema = "endfield-formal-original-stage-color-v1";
            public string sourceDto = Dto, sourceDtoSha256 = DtoSha;
            public string floorInput, floorInputSha256 = FloorSha, wallInput, wallInputSha256 = WallSha;
            public string floorShader, wallShader, floorMaterial, wallMaterial, floorMesh, wallMesh;
            public string qualification = "Original source geometry/TRS/BC7 mip blocks and actual captured material values. Ordinary movable URP camera; source draw87 active SDF/Base color and draw86 active texture-as-alpha/premultiplied color branches. Original full fixed-camera cores remain unchanged as evidence. Captured fog, dissolve, mask, ink-distort and near-camera-fade branches are inactive and validated below. No native MRT/MV/TAA, live sampler or live texture-pixel equality claim. Source headers select bilinear repeat (mip-point), global mip bias -1. Native floor shadow receiver and VisibilitySH AO remain separate pipeline effects; neither is invented in these materials.";
            public bool sourceFogInactive, sourceWallExtrasInactive;
            public Vector4 floorTint, floorBlendTint, floorBaseST, floorSdfST, wallTint;
            public float sdfSwitchStart, sdfSwitchEnd;
            public Matrix4x4 sourceToPreview, floorSourceLocal, wallSourceLocal;
        }

        public static void Configure(Matrix4x4 sourceToPreview, string generated, string results)
        {
            string repository = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string floorInputPath = Path.Combine(repository, FloorInput), wallInputPath = Path.Combine(repository, WallInput);
            EndfieldGridFarAssetImporter.VerifySha256(Dto, DtoSha);
            EndfieldGridFarAssetImporter.VerifySha256(floorInputPath, FloorSha);
            EndfieldGridFarAssetImporter.VerifySha256(wallInputPath, WallSha);
            var stage = JsonUtility.FromJson<StageDocument>(File.ReadAllText(Dto));
            var floor = JsonUtility.FromJson<FloorDocument>(File.ReadAllText(floorInputPath));
            var wall = JsonUtility.FromJson<WallDocument>(File.ReadAllText(wallInputPath));
            if (stage?.schema != "endfield-original-charinfo-stage-consumer-v1" || stage.stageHierarchy?.nodes?.Length != 4
                || floor?.schema != "endfield-captured-floor-unity-input-v1" || floor.textures?.Length != 2
                || wall?.schema != "endfield-captured-wall-unity-input-v1" || wall.textureWidth != 2048 || wall.textureHeight != 2048
                || wall.textureMips != 12 || !wall.textureSRGB)
                throw new InvalidDataException("Original stage input contract changed.");
            var floorRow = floor.rows.Single(x => x.@event == 87);
            byte[] floorGlobals = Read(floorRow.pixelConstants[1]), floorMaterialBytes = Read(floorRow.pixelConstants[2]);
            byte[] wallGlobals = Read(wall.pixelConstants[1]), wallDraw = Read(wall.pixelConstants[2]), wallMaterialBytes = Read(wall.pixelConstants[3]);
            ValidateInactiveBranches(floorGlobals, wallGlobals, wallDraw, wallMaterialBytes);
            var scene = SceneManager.GetActiveScene();
            var renderers = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var ground = renderers.Single(x => x.name == "Endfield_UI_Ground");
            var backdrop = renderers.Single(x => x.name == "Endfield_UI_Backdrop");
            var groundFilter = ground.GetComponent<MeshFilter>(); var backdropFilter = backdrop.GetComponent<MeshFilter>();
            if (groundFilter == null || backdropFilter == null) throw new InvalidOperationException("Existing preview stage MeshFilters are required.");
            var floorMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Meshes + "CharFloorEffect.asset");
            var wallMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Meshes + "GeoSphere001.asset");
            VerifyMesh(floorMesh, Path.Combine(Path.GetDirectoryName(Dto), "source/CharFloorEffect.mesh.json"), "5719AF7F843F1CA773029B3DAB751232BB06CD6CE22DB30C8AF99E295B742548");
            VerifyMesh(wallMesh, Path.Combine(Path.GetDirectoryName(Dto), "source/GeoSphere001.mesh.json"), "FF1CE7995A5C5167F8D651117CCB655E4838868BC5FBA0AF5E75352124DA7525");
            Matrix4x4 parent = stage.stageHierarchy.meshParent.Matrix;
            Matrix4x4 floorSource = parent * stage.stageHierarchy.nodes.Single(x => x.name == "CharFloorEffect").localTRS.Matrix;
            Matrix4x4 wallSource = parent * stage.stageHierarchy.nodes.Single(x => x.name == "GeoSphere001").localTRS.Matrix;
            Matrix4x4 floorLocal = ToExistingLocal(ground.transform, sourceToPreview * floorSource);
            Matrix4x4 wallLocal = ToExistingLocal(backdrop.transform, sourceToPreview * wallSource);
            string folder = generated + "/OriginalStage";
            EnsureFolder(folder);
            Texture2D sdfTexture = ImportTexture(floor.textures[0].payload, 2048, 2048, 1, false, folder + "/deco_charInfo_floor_output_1.asset");
            Texture2D baseTexture = ImportTexture(floor.textures[1].payload, 2048, 2048, 12, false, folder + "/T_D_CharFloor.asset");
            Texture2D wallTexture = ImportTexture(wall.texture, 2048, 2048, 12, true, folder + "/T_D_CharWall.asset");
            string floorMaterialPath = folder + "/M_CharInfoFloor.mat", wallMaterialPath = folder + "/M_charInfo_wall.mat";
            var floorMaterial = Material(floorMaterialPath, "HoShader/Endfield/URP/MenuFloor");
            floorMaterial.SetTexture("_BaseTex", baseTexture); floorMaterial.SetTexture("_BlendSDFTex", sdfTexture);
            SetST(floorMaterial, "_BaseTex", Vector(floorMaterialBytes, 6)); SetST(floorMaterial, "_BlendSDFTex", Vector(floorMaterialBytes, 5));
            floorMaterial.SetVector("_TintColor", Vector(floorMaterialBytes, 3)); floorMaterial.SetVector("_BlendTint", Vector(floorMaterialBytes, 4));
            floorMaterial.SetFloat("_TintColorIntensity", Float(floorMaterialBytes, 0, 2)); floorMaterial.SetFloat("_TintColorAlpha", Float(floorMaterialBytes, 1, 1));
            floorMaterial.SetFloat("_SDFSwitchStart", Float(floorMaterialBytes, 2, 0)); floorMaterial.SetFloat("_SDFSwitchEnd", Float(floorMaterialBytes, 2, 1));
            floorMaterial.SetFloat("_EndfieldStageMipBias", Float(floorGlobals, 26, 0)); floorMaterial.renderQueue = 2000;
            var wallMaterial = Material(wallMaterialPath, "HoShader/Endfield/URP/MenuWall");
            wallMaterial.SetTexture("_MainTex", wallTexture); SetST(wallMaterial, "_MainTex", Vector(wallMaterialBytes, 9));
            wallMaterial.SetVector("_TintColor", Vector(wallMaterialBytes, 4)); wallMaterial.SetFloat("_TintColorIntensity", Float(wallMaterialBytes, 1, 2));
            wallMaterial.SetFloat("_TintColorAlpha", Float(wallMaterialBytes, 1, 3)); wallMaterial.SetFloat("_UseMainTexAsAlpha", Float(wallMaterialBytes, 5, 1));
            wallMaterial.SetFloat("_MainTexMipmapBias", Float(wallMaterialBytes, 5, 2)); wallMaterial.SetFloat("_EndfieldStageMipBias", Float(wallGlobals, 26, 0));
            wallMaterial.SetFloat("_ExpThreshold", Float(wallMaterialBytes, 2, 1)); wallMaterial.SetFloat("_ExpIntensity", Float(wallMaterialBytes, 2, 2)); wallMaterial.renderQueue = 1999;
            EditorUtility.SetDirty(floorMaterial); EditorUtility.SetDirty(wallMaterial);
            AssetDatabase.SaveAssetIfDirty(floorMaterial); AssetDatabase.SaveAssetIfDirty(wallMaterial);
            Apply(ground, groundFilter, floorMesh, floorMaterial, floorLocal);
            Apply(backdrop, backdropFilter, wallMesh, wallMaterial, wallLocal);
            if (!string.IsNullOrEmpty(results))
            {
                Directory.CreateDirectory(results);
                var report = new Report { floorInput = floorInputPath, wallInput = wallInputPath,
                    floorShader = floorMaterial.shader.name, wallShader = wallMaterial.shader.name,
                    floorMaterial = floorMaterialPath, wallMaterial = wallMaterialPath,
                    floorMesh = AssetDatabase.GetAssetPath(floorMesh), wallMesh = AssetDatabase.GetAssetPath(wallMesh),
                    sourceFogInactive = true, sourceWallExtrasInactive = true,
                    floorTint = Vector(floorMaterialBytes, 3), floorBlendTint = Vector(floorMaterialBytes, 4),
                    floorBaseST = Vector(floorMaterialBytes, 6), floorSdfST = Vector(floorMaterialBytes, 5), wallTint = Vector(wallMaterialBytes, 4),
                    sdfSwitchStart = Float(floorMaterialBytes, 2, 0), sdfSwitchEnd = Float(floorMaterialBytes, 2, 1),
                    sourceToPreview = sourceToPreview, floorSourceLocal = floorSource, wallSourceLocal = wallSource };
                File.WriteAllText(Path.Combine(results, "formal-original-stage-bindings.json"), JsonUtility.ToJson(report, true));
            }
        }

        static void ValidateInactiveBranches(byte[] floorGlobal, byte[] wallGlobal, byte[] wallDraw, byte[] wallMaterial)
        {
            if (floorGlobal.Length != 1408 || wallGlobal.Length != 1760 || wallDraw.Length != 65360 || wallMaterial.Length != 464
                || Float(floorGlobal, 77, 1) != 0 || Float(floorGlobal, 80, 1) != 0 || Float(floorGlobal, 79, 3) != 1
                || Float(floorGlobal, 83, 2) != 0 || Float(floorGlobal, 76, 3) != -65535
                || Float(floorGlobal, 27, 1) != 1 || Float(wallGlobal, 27, 1) != 1
                || Vector(wallMaterial, 6) != Vector4.zero || Vector(wallMaterial, 7) != new Vector4(1, 0, 0, 1)
                || Vector(wallMaterial, 8) != new Vector4(1, 0, 0, 0) || Float(wallMaterial, 3, 1) != 0
                || Float(wallMaterial, 0, 0) != 0 || Float(wallMaterial, 0, 1) != 0 || Float(wallMaterial, 2, 3) != 0
                || Float(wallMaterial, 11, 0) != 0 || Float(wallMaterial, 13, 3) != 0 || Float(wallMaterial, 14, 1) != 0
                || Float(wallMaterial, 18, 0) != 0 || Float(wallMaterial, 18, 1) != 0
                || Float(wallMaterial, 19, 1) != 0 || Float(wallMaterial, 19, 3) != 0
                || Float(wallDraw, 4, 0) != 1000 || Float(wallDraw, 4, 1) != 0 || Vector(wallDraw, 13) != Vector4.zero)
                throw new InvalidDataException("Source stage has active external branches outside the selected ordinary URP color path.");
        }
        static void VerifyMesh(Mesh mesh, string source, string expectedSha)
        {
            if (mesh == null) throw new InvalidOperationException("Import the audited native stage geometry before replacing the preview stage.");
            if (expectedSha != null) EndfieldGridFarAssetImporter.VerifySha256(source, expectedSha);
            var data = JsonUtility.FromJson<MeshDocument>(File.ReadAllText(source));
            var positions = mesh.vertices; var uv = mesh.uv; var indices = mesh.GetIndices(0);
            if (data == null || positions.Length != data.m_VertexCount || uv.Length * 2 != data.uv0?.Length
                || data.positions?.Length != positions.Length * 3 || !indices.SequenceEqual(data.indices))
                throw new InvalidDataException("Imported original stage mesh coverage changed: " + mesh.name);
            for (int i = 0; i < positions.Length; i++)
            {
                for (int j = 0; j < 3; j++) if (positions[i][j] != data.positions[i * 3 + j]) throw new InvalidDataException("Original stage position changed.");
                for (int j = 0; j < 2; j++) if (uv[i][j] != data.uv0[i * 2 + j]) throw new InvalidDataException("Original stage UV changed.");
            }
        }
        static Matrix4x4 ToExistingLocal(Transform target, Matrix4x4 desiredWorld)
        {
            Matrix4x4 local = target.parent == null ? desiredWorld : target.parent.worldToLocalMatrix * desiredWorld;
            Matrix4x4 rebuilt = Matrix4x4.TRS(local.GetColumn(3), local.rotation, local.lossyScale);
            for (int i = 0; i < 16; i++) if (float.IsNaN(local[i]) || float.IsInfinity(local[i]) || Mathf.Abs(rebuilt[i] - local[i]) > 1e-3f)
                throw new InvalidOperationException("Existing stage parent introduces shear; refusing an approximate original transform.");
            return local;
        }
        static void Apply(MeshRenderer renderer, MeshFilter filter, Mesh mesh, Material material, Matrix4x4 local)
        {
            renderer.transform.localPosition = local.GetColumn(3); renderer.transform.localRotation = local.rotation; renderer.transform.localScale = local.lossyScale;
            filter.sharedMesh = mesh; renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; renderer.ResetBounds(); renderer.enabled = true;
            EditorUtility.SetDirty(renderer); EditorUtility.SetDirty(filter); EditorUtility.SetDirty(renderer.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.transform);
        }
        static Texture2D ImportTexture(FileId file, int width, int height, int mips, bool srgb, string path)
        {
            byte[] bytes = Read(file);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(width, height, TextureFormat.BC7, mips, !srgb) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(texture, path);
            }
            if (texture.width != width || texture.height != height || texture.mipmapCount != mips || texture.format != TextureFormat.BC7 || texture.isDataSRGB != srgb)
                throw new InvalidDataException("Original stage texture format changed: " + path);
            texture.LoadRawTextureData(bytes); texture.filterMode = FilterMode.Bilinear; texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 1; texture.mipMapBias = 0; texture.Apply(false, false);
            EditorUtility.SetDirty(texture); AssetDatabase.SaveAssetIfDirty(texture);
            return texture;
        }
        static Material Material(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName); if (shader == null) throw new InvalidOperationException("Formal stage shader unavailable: " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader; material.enableInstancing = true; material.doubleSidedGI = false;
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; return material;
        }
        static byte[] Read(FileId file)
        {
            if (file == null) throw new InvalidDataException("Missing original stage file reference.");
            EndfieldGridFarAssetImporter.VerifySha256(file.path, file.sha256);
            byte[] bytes = File.ReadAllBytes(file.path); if (bytes.LongLength != file.bytes) throw new InvalidDataException("Original stage input length changed."); return bytes;
        }
        static float Float(byte[] bytes, int row, int column) => BitConverter.ToSingle(bytes, row * 16 + column * 4);
        static Vector4 Vector(byte[] bytes, int row) => new Vector4(Float(bytes, row, 0), Float(bytes, row, 1), Float(bytes, row, 2), Float(bytes, row, 3));
        static void SetST(Material material, string texture, Vector4 st) { material.SetTextureScale(texture, new Vector2(st.x, st.y)); material.SetTextureOffset(texture, new Vector2(st.z, st.w)); }
        static void EnsureFolder(string folder)
        {
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal) || folder.Contains("..") || folder.Contains("\\")) throw new ArgumentException("Use an isolated Assets/ folder.");
            if (AssetDatabase.IsValidFolder(folder)) return;
            int slash = folder.LastIndexOf('/'); string parent = folder.Substring(0, slash);
            if (parent != "Assets") EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }
    }
}
