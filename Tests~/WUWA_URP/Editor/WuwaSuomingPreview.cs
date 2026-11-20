using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Local asset-validation scene builder. Raw assets live only in the ignored UnityProject.
public static class WuwaSuomingPreview
{
    const string Root = "Assets/WuwaPreview";
    const string ModelPath = Root + "/External/Suoming_BindPose.fbx";
    const string ReportRoot = "D:/WUWA_unpack/work/unity-validation";
    static readonly string[] Parts = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };

    [Serializable] class Report
    {
        public string unityVersion, graphicsApi, urpVersion, urpSource, urpPath;
        public bool diagnosticOnly = true;
        public int skinnedRenderers, vertices, triangles, bones, blendShapes, materialSlots;
        public string[] uvChannels, materials, errors;
        public string scene, image, animation, meshSource, vertexColorSource, uvSource, tangentSource, normalSource, bindingMap;
        public int fbxSplitVertices;
        public float stand1BlinkFrame72;
        public Vector3 actorEuler, posedBoundsSize;
        public List<ClipAudit> clips = new List<ClipAudit>();
    }
    [Serializable] class ClipAudit { public string name; public int bindings, missingBindings, remappedBindings, morphCurves; public float duration, frameRate; }
    [Serializable] class TextureSpecs { public TextureSpec[] textures; }
    [Serializable] class TextureSpec { public string name, filter, addressX, addressY; public bool sRGB; }
    [Serializable] class CurveSidecar { public string name; public float playbackFps; public MorphCurve[] morphCurves; }
    [Serializable] class MorphCurve { public string name; public CurveKey[] keys; }
    [Serializable] class CurveKey { public float time, value, inTangent, outTangent; public string mode; }

    class PskSection { public long offset; public int size, count; }
    static Mesh CanonicalMesh(SkinnedMeshRenderer smr, out Transform[] canonicalBones)
    {
        var path = Directory.GetFiles("D:/WUWA_unpack/extracted/3.8.0-resource3.8.12/suoming/base-model/converted", "R2T1SuomingMd10011.pskx", SearchOption.AllDirectories).Single();
        using var reader = new BinaryReader(File.OpenRead(path));
        var sections = new Dictionary<string, PskSection>();
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            var name = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(20)).TrimEnd('\0');
            reader.ReadInt32(); var size = reader.ReadInt32(); var count = reader.ReadInt32();
            sections[name] = new PskSection { offset = reader.BaseStream.Position, size = size, count = count };
            reader.BaseStream.Position += (long)size * count;
        }
        Vector3 ReadVector() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        var countPoints = sections["PNTS0000"].count;
        if (countPoints != 77701) throw new InvalidDataException("Canonical point identity mismatch");
        var positions = new Vector3[countPoints]; var normals = new Vector3[countPoints]; var colors = new Color32[countPoints];
        reader.BaseStream.Position = sections["PNTS0000"].offset;
        for (int i = 0; i < countPoints; i++) { var value = ReadVector(); positions[i] = new Vector3(-value.x, value.y, value.z) * .01f; }
        reader.BaseStream.Position = sections["VTXNORMS"].offset;
        for (int i = 0; i < countPoints; i++) { var value = ReadVector(); normals[i] = new Vector3(-value.x, value.y, value.z); }
        reader.BaseStream.Position = sections["VERTEXCOLOR"].offset;
        for (int i = 0; i < countPoints; i++) colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
        var uv = new Vector2[4][]; for (int c = 0; c < 4; c++) uv[c] = new Vector2[countPoints];
        reader.BaseStream.Position = sections["VTXW0000"].offset;
        var wedgeToPoint = new int[countPoints]; var seen = new HashSet<int>();
        for (int i = 0; i < countPoints; i++)
        {
            var start = reader.BaseStream.Position; var point = reader.ReadInt32(); var u = reader.ReadSingle(); var v = reader.ReadSingle();
            if (!seen.Add(point)) throw new InvalidDataException("Canonical wedge mapping is not one-to-one");
            wedgeToPoint[i] = point; uv[0][point] = new Vector2(u, 1-v); reader.BaseStream.Position = start + sections["VTXW0000"].size;
        }
        for (int c = 1; c < 4; c++)
        {
            reader.BaseStream.Position = sections["EXTRAUVS" + (c-1)].offset;
            for (int i = 0; i < countPoints; i++) uv[c][wedgeToPoint[i]] = new Vector2(reader.ReadSingle(), 1-reader.ReadSingle());
        }
        var triangles = Enumerable.Range(0, 7).Select(_ => new List<int>()).ToArray();
        reader.BaseStream.Position = sections["FACE3200"].offset;
        for (int i = 0; i < sections["FACE3200"].count; i++)
        {
            var a = reader.ReadInt32(); var b = reader.ReadInt32(); var c = reader.ReadInt32(); var material = reader.ReadByte(); reader.ReadByte(); reader.ReadInt32();
            triangles[material].Add(wedgeToPoint[a]); triangles[material].Add(wedgeToPoint[b]); triangles[material].Add(wedgeToPoint[c]);
        }
        var oldBones = smr.bones; var oldBindposes = smr.sharedMesh.bindposes;
        var oldLookup = oldBones.Select((bone, index) => (bone, index)).ToDictionary(pair => pair.bone.name, pair => pair.index);
        var boneCount = sections["REFSKELT"].count; canonicalBones = new Transform[boneCount]; var bindposes = new Matrix4x4[boneCount];
        reader.BaseStream.Position = sections["REFSKELT"].offset;
        for (int i = 0; i < boneCount; i++)
        {
            var start = reader.BaseStream.Position; var name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(64)).TrimEnd('\0');
            var index = oldLookup[name]; canonicalBones[i] = oldBones[index]; bindposes[i] = oldBindposes[index]; reader.BaseStream.Position = start + sections["REFSKELT"].size;
        }
        var influences = Enumerable.Range(0, countPoints).Select(_ => new List<BoneWeight1>()).ToArray();
        reader.BaseStream.Position = sections["RAWWEIGHTS"].offset;
        for (int i = 0; i < sections["RAWWEIGHTS"].count; i++) { var weight = reader.ReadSingle(); var point = reader.ReadInt32(); var bone = reader.ReadInt32(); influences[point].Add(new BoneWeight1 { boneIndex = bone, weight = weight }); }
        var mesh = new Mesh { name = "Suoming_Canonical77701", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = positions; mesh.normals = normals; mesh.colors32 = colors; mesh.bindposes = bindposes;
        for (int c = 0; c < 4; c++) mesh.SetUVs(c, uv[c]);
        mesh.subMeshCount = 7; for (int i = 0; i < 7; i++) mesh.SetTriangles(triangles[i], i, false);
        using (var counts = new NativeArray<byte>(influences.Select(list => checked((byte)list.Count)).ToArray(), Allocator.Temp))
        using (var weights = new NativeArray<BoneWeight1>(influences.SelectMany(list => list.OrderByDescending(value => value.weight)).ToArray(), Allocator.Temp)) mesh.SetBoneWeights(counts, weights);
        var morphs = new List<(string name, int count)>();
        reader.BaseStream.Position = sections["MRPHINFO"].offset;
        for (int i = 0; i < sections["MRPHINFO"].count; i++) morphs.Add((System.Text.Encoding.UTF8.GetString(reader.ReadBytes(64)).TrimEnd('\0'), reader.ReadInt32()));
        reader.BaseStream.Position = sections["MRPHDATA"].offset;
        foreach (var morph in morphs)
        {
            var deltas = new Vector3[countPoints]; var deltaNormals = new Vector3[countPoints];
            for (int i = 0; i < morph.count; i++) { var delta = ReadVector(); var normal = ReadVector(); var point = reader.ReadInt32(); deltas[point] = new Vector3(-delta.x, -delta.y, delta.z) * .01f; deltaNormals[point] = new Vector3(-normal.x, -normal.y, normal.z); }
            mesh.AddBlendShapeFrame(morph.name, 100, deltas, deltaNormals, null);
        }
        mesh.RecalculateBounds();
        var tangentBytes = File.ReadAllBytes("D:/WUWA_unpack/captures/unknown/20261120-character-preview/raw/FrameAnalysis-2026-11-20-132248-锁暝1/000019-vb1=373ef191-vs=b8bdb2649e98400c-ps=8d816b58e6790376.buf");
        if (tangentBytes.Length != countPoints*8) throw new InvalidDataException("Original tangent stream size mismatch");
        float Snorm(byte value) => Mathf.Max(unchecked((sbyte)value)/127f, -1);
        var tangents = new Vector4[countPoints];
        for (int i = 0; i < countPoints; i++)
        {
            var offset = i*8;
            tangents[i] = new Vector4(-Snorm(tangentBytes[offset]), -Snorm(tangentBytes[offset+1]), Snorm(tangentBytes[offset+2]), -Mathf.Sign(Snorm(tangentBytes[offset+7])));
            normals[i] = new Vector3(-Snorm(tangentBytes[offset+4]), -Snorm(tangentBytes[offset+5]), Snorm(tangentBytes[offset+6]));
        }
        mesh.normals = normals;
        mesh.tangents = tangents;
        Ensure(Root + "/Geometry"); var meshPath = Root + "/Geometry/Suoming_Canonical77701.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh); }
        else AssetDatabase.CreateAsset(mesh, meshPath);
        return mesh;
    }
    [Serializable] class TransformAudit { public string path; public Vector3 position, euler, scale; }
    [Serializable] class BindingAudit { public string path, property, type; public float first, last; }
    [Serializable] class SplitAudit { public string mode; public int vertices, triangles, normals, tangents; }
    [Serializable] class SplitAudits { public List<SplitAudit> variants = new List<SplitAudit>(); }
    [Serializable] class AnimatorAudit
    {
        public bool passed, controllerAssigned, defaultStateIsStand1, shaderHasError;
        public float blinkAtFrame72, normalizedTime;
        public string controller, rootEuler, regionFilter, regionWrap;
    }
    [Serializable] class BridgeAudit
    {
        public List<TransformAudit> modelTransforms = new List<TransformAudit>(), animationTransforms = new List<TransformAudit>();
        public List<BindingAudit> bindings = new List<BindingAudit>();
        public Vector3[] positions, normals; public Vector4[] tangents; public Color[] colors;
        public Bounds localBounds; public string rendererPath, rootBonePath; public int[] firstTriangles; public Vector2[] uv0;
    }

    public static void AuditBridge()
    {
        Ensure(ReportRoot);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var animation = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/External/Animations/Stand1.fbx");
        var audit = new BridgeAudit();
        foreach (var item in model.GetComponentsInChildren<Transform>(true)) audit.modelTransforms.Add(new TransformAudit { path = AnimationUtility.CalculateTransformPath(item, model.transform), position = item.localPosition, euler = item.localEulerAngles, scale = item.localScale });
        foreach (var item in animation.GetComponentsInChildren<Transform>(true)) audit.animationTransforms.Add(new TransformAudit { path = AnimationUtility.CalculateTransformPath(item, animation.transform), position = item.localPosition, euler = item.localEulerAngles, scale = item.localScale });
        var clip = AssetDatabase.LoadAllAssetsAtPath(Root + "/External/Animations/Stand1.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            audit.bindings.Add(new BindingAudit { path = binding.path, property = binding.propertyName, type = binding.type.Name, first = curve.Evaluate(0), last = curve.Evaluate(clip.length) });
        }
        var smr = model.GetComponentInChildren<SkinnedMeshRenderer>(); var mesh = smr.sharedMesh;
        audit.positions = mesh.vertices.Take(12).ToArray(); audit.normals = mesh.normals.Take(12).ToArray(); audit.tangents = mesh.tangents.Take(12).ToArray(); audit.colors = mesh.colors.Take(12).ToArray(); audit.localBounds = mesh.bounds;
        audit.firstTriangles = mesh.GetIndices(0).Take(12).ToArray(); audit.uv0 = mesh.uv.Take(12).ToArray();
        audit.rendererPath = AnimationUtility.CalculateTransformPath(smr.transform, model.transform); audit.rootBonePath = AnimationUtility.CalculateTransformPath(smr.rootBone, model.transform);
        File.WriteAllText(ReportRoot + "/bridge-hierarchy-bindings.json", JsonUtility.ToJson(audit, true));
        Debug.Log("WUWA bridge audit written");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    public static void AuditVertexSplit()
    {
        var audit = new SplitAudits();
        foreach (var mode in new[] { ModelImporterTangents.Import, ModelImporterTangents.None, ModelImporterTangents.CalculateMikk })
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            importer.importTangents = mode; importer.SaveAndReimport();
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
            audit.variants.Add(new SplitAudit { mode = mode.ToString(), vertices = mesh.vertexCount, triangles = mesh.triangles.Length / 3, normals = mesh.normals.Length, tangents = mesh.tangents.Length });
        }
        var restore = (ModelImporter)AssetImporter.GetAtPath(ModelPath); restore.importTangents = ModelImporterTangents.Import; restore.SaveAndReimport();
        File.WriteAllText(ReportRoot + "/vertex-split-variants.json", JsonUtility.ToJson(audit, true));
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    public static void ValidateSavedAnimator()
    {
        EditorSceneManager.OpenScene(Root + "/Scenes/SuomingInputs.unity");
        SessionState.SetBool("WUWA.ValidateAnimatorPlayMode", true);
        EditorApplication.EnterPlaymode();
    }

    static int playValidationTicks;
    [InitializeOnLoadMethod]
    static void ResumePlayValidation()
    {
        if (SessionState.GetBool("WUWA.ValidateAnimatorPlayMode", false)) EditorApplication.update += TickPlayValidation;
    }

    static void TickPlayValidation()
    {
        if (!EditorApplication.isPlaying || ++playValidationTicks < 20) return;
        EditorApplication.update -= TickPlayValidation; SessionState.SetBool("WUWA.ValidateAnimatorPlayMode", false);
        var actor = GameObject.Find("Suoming"); var animator = actor.GetComponent<Animator>(); var smr = actor.GetComponentInChildren<SkinnedMeshRenderer>();
        var controller = animator.runtimeAnimatorController as AnimatorController;
        var audit = new AnimatorAudit { controllerAssigned = controller, controller = controller ? AssetDatabase.GetAssetPath(controller) : "", defaultStateIsStand1 = controller && controller.layers.Length > 0 && controller.layers[0].stateMachine.defaultState.name == "Stand1" };
        animator.Rebind(); animator.Update(0); animator.Play("Stand1", 0, 0); animator.Update(0); animator.Update(72f/30f);
        audit.blinkAtFrame72 = smr.GetBlendShapeWeight(smr.sharedMesh.GetBlendShapeIndex("E_Close")); audit.normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        audit.rootEuler = actor.transform.eulerAngles.ToString("R");
        var region = (TextureImporter)AssetImporter.GetAtPath(Root + "/External/Textures/T_R2T1SuomingMd10011Up_RGID.png"); audit.regionFilter = region.filterMode.ToString(); audit.regionWrap = region.wrapModeU.ToString();
        audit.shaderHasError = ShaderUtil.ShaderHasError(Shader.Find("HoShader/WutheringWaves/URP/Diagnostics/SurfaceInputs"));
        audit.passed = audit.controllerAssigned && audit.defaultStateIsStand1 && Mathf.Abs(audit.blinkAtFrame72-100)<.01f && actor.transform.eulerAngles.sqrMagnitude<1e-8f && !audit.shaderHasError && region.filterMode == FilterMode.Point;
        File.WriteAllText(ReportRoot + "/saved-animator-validation.json", JsonUtility.ToJson(audit, true));
        Debug.Log("WUWA saved animator verification: " + audit.passed + ", blink=" + audit.blinkAtFrame72);
        if (Application.isBatchMode) EditorApplication.Exit(audit.passed ? 0 : 2);
    }

    static void Ensure(string directory) { Directory.CreateDirectory(directory); }
    static string Asset(string path) => path.Replace('\\', '/');
    static void RenderImage(Camera camera, string imagePath)
    {
        var target = new RenderTexture(1000, 1200, 24, RenderTextureFormat.ARGB32); target.Create();
        RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        var previous = RenderTexture.active; RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
        File.WriteAllBytes(imagePath, image.EncodeToPNG()); RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
    }

    [MenuItem("HoShader/WUWA/Build Suoming Input Preview")]
    public static void Build()
    {
        Ensure(ReportRoot);
        try { BuildInternal(); }
        catch (Exception error)
        {
            File.WriteAllText(ReportRoot + "/failure.txt", error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw;
        }
    }

    static void BuildInternal()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (!importer) throw new InvalidOperationException("Missing bridge model: " + ModelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.importBlendShapes = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.weldVertices = false;
        importer.meshOptimizationFlags = (MeshOptimizationFlags)0;
        importer.optimizeGameObjects = false;
        importer.preserveHierarchy = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.Import;
        importer.skinWeights = ModelImporterSkinWeights.Custom;
        importer.maxBonesPerVertex = 8;
        importer.minBoneWeight = 0;
        importer.SaveAndReimport();

        var specPath = Root + "/External/texture-import.json";
        if (File.Exists(specPath))
        {
            foreach (var texture in JsonUtility.FromJson<TextureSpecs>(File.ReadAllText(specPath)).textures)
            {
                var path = Root + "/External/Textures/" + texture.name + ".png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!ti) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = texture.sRGB;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.filterMode = texture.filter == "TF_Nearest" ? FilterMode.Point : texture.filter == "TF_Trilinear" ? FilterMode.Trilinear : FilterMode.Bilinear;
                ti.wrapModeU = texture.addressX == "TA_Clamp" ? TextureWrapMode.Clamp : texture.addressX == "TA_Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
                ti.wrapModeV = texture.addressY == "TA_Clamp" ? TextureWrapMode.Clamp : texture.addressY == "TA_Mirror" ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 8192;
                ti.SaveAndReimport();
            }
        }
        Ensure(Root + "/Settings"); Ensure(Root + "/Materials"); Ensure(Root + "/Animations");
        var rendererPath = Root + "/Settings/WuwaRenderer.asset";
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (!renderer) { renderer = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(renderer, rendererPath); }
        var pipelinePath = Root + "/Settings/WuwaURP.asset";
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (!pipeline) { pipeline = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(pipeline, pipelinePath); }
        pipeline.renderScale = 1;
        pipeline.msaaSampleCount = 1;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        PlayerSettings.colorSpace = ColorSpace.Linear;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
        PrefabUtility.UnpackPrefabInstance(actor, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        actor.name = "Suoming";
        var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (renderers.Length != 1) throw new InvalidOperationException("Expected one complete skinned renderer, found " + renderers.Length);
        var smr = renderers[0]; var fbxSplitCount = smr.sharedMesh.vertexCount;
        var mesh = CanonicalMesh(smr, out var canonicalBones); smr.sharedMesh = mesh; smr.bones = canonicalBones; smr.localBounds = mesh.bounds;
        var shader = Shader.Find("HoShader/WutheringWaves/URP/Diagnostics/SurfaceInputs");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Input diagnostic shader is missing or has errors.");
        var materials = new List<Material>();
        foreach (var part in Parts)
        {
            var materialPath = Root + "/Materials/" + part + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, materialPath); }
            material.shader = shader;
            var prefix = "T_R2T1SuomingMd10011" + part;
            foreach (var pair in new[] { ("_BaseMap", "_D"), ("_TypeMask", "_FTM"), ("_PackedNormal", "_N"), ("_RegionMap", "_RGID") })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/External/Textures/" + prefix + pair.Item2 + ".png");
                if (texture) material.SetTexture(pair.Item1, texture);
            }
            material.SetFloat("_ViewMode", 0); materials.Add(material); EditorUtility.SetDirty(material);
        }
        smr.sharedMaterials = materials.ToArray(); smr.updateWhenOffscreen = true;

        var report = new Report { unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            skinnedRenderers = renderers.Length, vertices = mesh.vertexCount, triangles = mesh.triangles.Length / 3,
            bones = smr.bones.Length, blendShapes = mesh.blendShapeCount, materialSlots = mesh.subMeshCount,
            materials = materials.Select(m => m.name).ToArray() };
        report.fbxSplitVertices = fbxSplitCount; report.meshSource = "Canonical PSKX PNTS0000/REFSKELT/RAWWEIGHTS/MRPHINFO/MRPHDATA; positions (-X,Y,Z)*0.01; bindposes matched FBX bone names";
        report.normalSource = "Original WWMI vb1 offset4 R8G8B8A8_SNORM, GPU->Unity(-X,-Y,Z), max(sbyte/127,-1); no regeneration or normalization";
        report.vertexColorSource = "Raw PSKX VERTEXCOLOR UNorm8, no sRGB conversion"; report.uvSource = "PSKX VTXW0000 + EXTRAUVS0..2, one wedge per original point; (u,1-v) Blender/PNG convention";
        report.tangentSource = "Original WWMI draw000019 vb1=373ef191 stride8: ATTRIBUTE1 SNORM8 tangent xyz mapped GPU->Unity(-X,-Y,Z), handedness=-ATTRIBUTE2.w for UV V reflection; no Mikk regeneration";
        report.bindingMap = "Animation FBX root is Suoming_Rig; map empty path to Suoming_Rig and prefix every descendant with Suoming_Rig/. Actor root remains identity.";
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UniversalRenderPipeline).Assembly);
        report.urpVersion = package.version; report.urpSource = package.source.ToString(); report.urpPath = package.resolvedPath;
        var uv = new List<Vector4>(); var uvInfo = new List<string>();
        for (int channel = 0; channel < 4; channel++) { mesh.GetUVs(channel, uv); uvInfo.Add(channel + ":" + uv.Count); }
        report.uvChannels = uvInfo.ToArray();
        var animator = actor.GetComponent<Animator>(); if (!animator) animator = actor.AddComponent<Animator>();
        animator.avatar = null;
        AnimationClip stand = null;
        var animationDirectory = Root + "/External/Animations";
        if (Directory.Exists(animationDirectory))
        {
            foreach (var path in Directory.GetFiles(animationDirectory, "*.fbx"))
            {
                var ai = AssetImporter.GetAtPath(Asset(path)) as ModelImporter;
                ai.animationType = ModelImporterAnimationType.Generic; ai.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                ai.sourceAvatar = null; ai.importAnimation = true; ai.materialImportMode = ModelImporterMaterialImportMode.None;
                ai.animationCompression = ModelImporterAnimationCompression.Off; ai.SaveAndReimport();
                foreach (var imported in AssetDatabase.LoadAllAssetsAtPath(Asset(path)).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    var clipPath = Root + "/Animations/" + name + ".anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if (!clip) { clip = new AnimationClip { name = name }; AssetDatabase.CreateAsset(clip, clipPath); }
                    clip.ClearCurves(); clip.frameRate = 30;
                    int remapped = 0;
                    var remappedBindings = new List<EditorCurveBinding>(); var remappedCurves = new List<AnimationCurve>();
                    foreach (var sourceBinding in AnimationUtility.GetCurveBindings(imported))
                    {
                        var binding = sourceBinding; binding.path = "Suoming_Rig" + (binding.path.Length > 0 ? "/" + binding.path : "");
                        if (!actor.transform.Find(binding.path)) throw new InvalidDataException("Unresolved precise animation path: " + binding.path);
                        remappedBindings.Add(binding); remappedCurves.Add(AnimationUtility.GetEditorCurve(imported, sourceBinding)); remapped++;
                    }
                    var sidecarPath = Path.ChangeExtension(path, ".curves.json"); int morphCount = 0;
                    if (File.Exists(sidecarPath))
                    {
                        var sidecar = JsonUtility.FromJson<CurveSidecar>(File.ReadAllText(sidecarPath)); clip.frameRate = sidecar.playbackFps;
                        foreach (var morph in sidecar.morphCurves ?? Array.Empty<MorphCurve>())
                        {
                            if (mesh.GetBlendShapeIndex(morph.name) < 0) throw new InvalidDataException("Morph sidecar has no exact mesh target: " + morph.name);
                            var sourceKeys = morph.keys ?? Array.Empty<CurveKey>(); var keys = new Keyframe[sourceKeys.Length];
                            for (int k = 0; k < sourceKeys.Length; k++)
                            {
                                var key = sourceKeys[k]; var incoming = key.inTangent*100; var outgoing = key.outTangent*100;
                                if (key.mode == "RCIM_Linear")
                                {
                                    incoming = k > 0 ? (key.value-sourceKeys[k-1].value)*100/Mathf.Max(key.time-sourceKeys[k-1].time, 1e-8f) : 0;
                                    outgoing = k+1 < sourceKeys.Length ? (sourceKeys[k+1].value-key.value)*100/Mathf.Max(sourceKeys[k+1].time-key.time, 1e-8f) : 0;
                                }
                                if (key.mode == "RCIM_Constant") outgoing = float.PositiveInfinity;
                                keys[k] = new Keyframe(key.time, key.value*100, incoming, outgoing);
                            }
                            var curve = new AnimationCurve(keys);
                            remappedBindings.Add(EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(smr.transform, actor.transform), typeof(SkinnedMeshRenderer), "blendShape." + morph.name)); remappedCurves.Add(curve); morphCount++;
                        }
                    }
                    AnimationUtility.SetEditorCurves(clip, remappedBindings.ToArray(), remappedCurves.ToArray());
                    var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = name == "Stand1" || name.EndsWith("_Loop") || name.StartsWith("Team_Stand"); AnimationUtility.SetAnimationClipSettings(clip, settings); EditorUtility.SetDirty(clip);
                    var bindings = AnimationUtility.GetCurveBindings(clip);
                    report.clips.Add(new ClipAudit { name = name, bindings = bindings.Length, missingBindings = bindings.Count(b => b.path.Length > 0 && !actor.transform.Find(b.path)), remappedBindings = remapped, morphCurves = morphCount, duration = clip.length, frameRate = clip.frameRate });
                    Debug.Log("WUWA clip mapped: " + name + ", bindings=" + bindings.Length + ", morphs=" + morphCount);
                    if (name.Equals("Stand1", StringComparison.OrdinalIgnoreCase)) stand = clip;
                }
            }
        }
        if (!stand) throw new InvalidDataException("Stand1 clip missing");
        stand.SampleAnimation(actor, 72f/30f); var blinkIndex = mesh.GetBlendShapeIndex("E_Close"); report.stand1BlinkFrame72 = smr.GetBlendShapeWeight(blinkIndex);
        if (Mathf.Abs(report.stand1BlinkFrame72-100) > .01f) throw new InvalidDataException("Stand1 frame72 blink mismatch: " + report.stand1BlinkFrame72);
        stand.SampleAnimation(actor, 0); report.animation = stand.name; report.actorEuler = actor.transform.eulerAngles;
        Ensure(Root + "/Animations"); var controllerPath = Root + "/Animations/Suoming.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath); if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var layers = controller.layers; layers[0].defaultWeight = 1; controller.layers = layers;
        var machine = controller.layers[0].stateMachine; foreach (var state in machine.states) machine.RemoveState(state.state);
        var idle = machine.AddState("Stand1"); idle.motion = stand; machine.defaultState = idle; animator.runtimeAnimatorController = controller; animator.enabled = true; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var baked = new Mesh(); smr.BakeMesh(baked); var bounds = new Bounds(smr.transform.TransformPoint(baked.bounds.center), Vector3.zero); foreach (var point in baked.vertices) bounds.Encapsulate(smr.transform.TransformPoint(point)); UnityEngine.Object.DestroyImmediate(baked); report.posedBoundsSize = bounds.size;
        var cameraObject = new GameObject("PreviewCamera"); var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.11f, .13f, .16f);
        camera.nearClipPlane = .01f; camera.farClipPlane = 1000;
        camera.fieldOfView = 28;
        var height = Mathf.Max(bounds.size.y, .1f);
        camera.transform.position = bounds.center + new Vector3(0, height * .06f, height * 2.7f);
        camera.transform.LookAt(bounds.center + Vector3.up * height * .03f);
        cameraObject.tag = "MainCamera";
        var cameraData = camera.GetUniversalAdditionalCameraData(); cameraData.renderPostProcessing = false;
        Ensure(Root + "/Scenes"); report.scene = Root + "/Scenes/SuomingInputs.unity";
        EditorSceneManager.SaveScene(scene, report.scene);
        AssetDatabase.SaveAssets();
        var imagePath = ReportRoot + "/suoming-inputs.png";
        RenderImage(camera, imagePath);
        foreach (var part in new[] { "Up", "Down", "Cloth" }) materials.Single(material => material.name == part).SetFloat("_ViewMode", 9);
        RenderImage(camera, ReportRoot + "/suoming-body-normal.png");
        foreach (var material in materials) { material.SetFloat("_ViewMode", 0); EditorUtility.SetDirty(material); }
        EditorSceneManager.SaveScene(scene, report.scene); AssetDatabase.SaveAssets();
        report.image = imagePath; report.errors = report.clips.Where(c => c.missingBindings > 0).Select(c => c.name + ": missing bindings " + c.missingBindings).ToArray();
        File.WriteAllText(ReportRoot + "/import-render-report.json", JsonUtility.ToJson(report, true));
        if (mesh.vertexCount != 77701 || mesh.triangles.Length != 295788 || mesh.blendShapeCount != 161 || mesh.subMeshCount != 7)
            throw new InvalidOperationException("Imported mesh identity counts changed; inspect the report.");
        if (File.Exists(ReportRoot + "/failure.txt")) File.Delete(ReportRoot + "/failure.txt");
        Debug.Log("WUWA input preview built: " + imagePath);
        if (Application.isBatchMode) EditorApplication.Exit(report.errors.Length == 0 ? 0 : 2);
    }
}
