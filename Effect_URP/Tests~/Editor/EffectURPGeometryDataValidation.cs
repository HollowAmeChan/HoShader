using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.EffectURP.Editor;
using HoUrpExtension.GeometryData;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Optional integration fixture: copy only into a disposable project with HoUrpExtension.
public static class EffectURPGeometryDataValidation
{
    private static readonly List<string> Checks = new List<string>();
    private static string Output => Environment.GetEnvironmentVariable("HO_EFFECT_GD_VALIDATION_OUTPUT") ??
        throw new InvalidOperationException("Specify HO_EFFECT_GD_VALIDATION_OUTPUT for this disposable test.");
    private static UniversalRendererData rendererData;
    private static HoGeometryDataRendererFeature feature;
    private static Camera camera;
    private static RenderTexture target;
    private static Texture2D readback;
    private static Material material;
    private static GameObject subject;
    private static Mesh mesh;
    private static Renderer renderer;
    private static HoGeometryDataOutlineCorrection producer;

    public static void Run()
    {
        if (!Application.isBatchMode || !Path.IsPathRooted(Output) || (Directory.Exists(Output) && Directory.EnumerateFileSystemEntries(Output).Any()))
            throw new InvalidOperationException("Use a disposable batch host and a fresh absolute output folder.");
        Directory.CreateDirectory(Output);
        var oldGraphics = GraphicsSettings.defaultRenderPipeline;
        var oldQuality = QualitySettings.renderPipeline;
        bool oldBatching = GraphicsSettings.useScriptableRenderPipelineBatching;
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            ConfigurePipeline();
            var volume = new GameObject("Geometry controls").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile.Add<HoGeometryDataVolume>().enable.Override(true);
            var shader = Shader.Find("Ho/Effect/URP/Layered Toon");
            Require(shader != null && shader.keywordSpace.FindKeyword("_HO_GD_OUTLINE").isValid,
                "Effect URP exposes the local GD outline keyword");
            material = new Material(shader);
            material.SetFloat("_SurfaceEnabled",0);
            material.SetFloat("_CastShadows",0);
            material.SetFloat("_EnableOutline",1);
            material.SetColor("_OutlineColor",Color.white);
            material.SetFloat("_OutlineLighting",0);
            material.SetFloat("_OutlineShadow",0);
            material.SetFloat("_OutlineWidth",120f);
            material.SetFloat("_OutlineVertexWidth",4);
            material.SetFloat("_OutlineVertexColorMode",3);
            EffectMaterialUtility.Sync(material);
            subject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh = Object.Instantiate(subject.GetComponent<MeshFilter>().sharedMesh);
            if(mesh.tangents.Length != mesh.vertexCount)mesh.RecalculateTangents();
            subject.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = subject.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            mesh.colors = Enumerable.Repeat(new Color(.1f,.8f,.2f,0),mesh.vertexCount).ToArray();
            camera = new GameObject("GD camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0,0,-3);
            camera.orthographic = true;
            camera.orthographicSize = 1.2f;
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.black;
            target = new RenderTexture(192,192,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            camera.targetTexture = target;
            readback = new Texture2D(192,192,TextureFormat.RGBAFloat,false,true);

            CompareFallback("No producer falls back without reading the mesh's zero alpha");
            producer = subject.AddComponent<HoGeometryDataOutlineCorrection>();
            Require(producer.Prepare(),"The production GD builder prepares the mesh");
            var data = HoGeometryDataOutlineCorrectionBuilder.Build(mesh);
            Require(data.Any(v => Mathf.Abs(v.w-1)>.01f),"The fixture contains a nontrivial GD thickness correction");
            CompareToVertexColours(data,"Production GD matches the RGBA reference and ignores mesh vertex colours");
            Require(HoOutlineDataRegistry.IsPublished(producer) &&
                (HoGeometryRendererBinding.GetManagedValue(renderer)>>16)>0,
                "The production Renderer binding and publish pass supply this draw");
            File.WriteAllBytes(Path.Combine(Output,"gd-cube.png"),readback.EncodeToPNG());

            subject.transform.localScale = new Vector3(-1.15f,.6f,.9f);
            subject.transform.rotation = Quaternion.Euler(12,28,18);
            CompareToVertexColours(data,"GD handles mirrored nonuniform transforms");
            rendererData.renderingMode = RenderingMode.ForwardPlus;
            CompareToVertexColours(data,"GD works in Forward+ with the same producer");
            rendererData.renderingMode = RenderingMode.Forward;

            var originalTangents = mesh.tangents;
            var mirroredTangents = (Vector4[])originalTangents.Clone();
            for(int i=0;i<mirroredTangents.Length;i+=2)mirroredTangents[i].w *= -1;
            mesh.tangents = mirroredTangents;
            Require(producer.Prepare(),"GD rebuilds after tangent handedness changes");
            var mirroredData = HoGeometryDataOutlineCorrectionBuilder.Build(mesh);
            CompareToVertexColours(mirroredData,"GD respects mirrored tangent handedness");
            mesh.tangents = originalTangents;
            producer.Prepare();

            var halfWidth = data.Select(v => new Vector4(v.x,v.y,v.z,.5f)).ToArray();
            SetPreparedData(halfWidth);
            CompareToVertexColours(halfWidth,"GD alpha 0.5 is half width without a second vertex-colour multiplier");
            var zeroWidth = data.Select(v => new Vector4(v.x,v.y,v.z,0)).ToArray();
            SetPreparedData(zeroWidth);
            CompareToVertexColours(zeroWidth,"GD alpha zero deletes the outline",false);
            Require(Capture().All(c=>c.r<.01f),"GD zero thickness does not leave a shell");
            SetPreparedData(data);

            int[] triangles = mesh.triangles;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(triangles.Take(18).ToArray(),0);
            mesh.SetTriangles(triangles.Skip(18).ToArray(),1);
            renderer.sharedMaterials = new[] { material,material };
            Require(producer.Prepare(),"GD rebuilds a mesh with multiple submeshes");
            CompareToVertexColours(data,"GD uses full-mesh vertex indices across material submeshes");
            mesh.subMeshCount = 1;
            mesh.SetTriangles(triangles,0);
            renderer.sharedMaterials = new[] { material };
            producer.Prepare();

            feature.SetActive(false);
            CompareFallback("Disabling Ho-GeometryData falls back to full mesh-normal width");
            feature.SetActive(true);
            producer.enabled = false;
            CompareFallback("An unbound Renderer falls back to full mesh-normal width");
            producer.enabled = true;
            producer.Prepare();

            uint boundValue = HoGeometryRendererBinding.GetManagedValue(renderer);
            ((MeshRenderer)renderer).SetShaderUserValue(0xffff0000u);
            CompareFallback("An out-of-range GD slot safely falls back");
            ((MeshRenderer)renderer).SetShaderUserValue(boundValue);

            ValidateInstancing(data);
            ValidateSkin();
            foreach(var message in ShaderUtil.GetShaderMessages(shader))
                Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,
                    "Shader compiled: "+message.message);
            Checks.Insert(0,$"{Application.unityVersion}; {SystemInfo.graphicsDeviceType}; {QualitySettings.activeColorSpace}; production Ho-GeometryData");
            File.WriteAllLines(Path.Combine(Output,"validation.txt"),Checks);
            Debug.Log("HO_EFFECT_GD_VALIDATION_PASS "+Checks.Count+" checks; "+Output);
        }
        catch(Exception error)
        {
            File.WriteAllText(Path.Combine(Output,"failure.txt"),error+"\n"+string.Join("\n",Checks));
            throw;
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = oldGraphics;
            QualitySettings.renderPipeline = oldQuality;
            GraphicsSettings.useScriptableRenderPipelineBatching = oldBatching;
            ShaderUtil.allowAsyncCompilation = oldAsync;
        }
    }

    private static void ConfigurePipeline()
    {
        rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        feature = ScriptableObject.CreateInstance<HoGeometryDataRendererFeature>();
        feature.name = "Ho-GeometryData";
        rendererData.rendererFeatures.Add(feature);
        feature.Create();
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        pipeline.msaaSampleCount = 1;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    private static void ValidateInstancing(Vector4[] data)
    {
        material.enableInstancing = true;
        GraphicsSettings.useScriptableRenderPipelineBatching = false;
        Vector3 oldPosition = subject.transform.localPosition,oldScale = subject.transform.localScale;
        Quaternion oldRotation = subject.transform.localRotation;
        subject.transform.SetPositionAndRotation(new Vector3(-.48f,0,0),Quaternion.identity);
        subject.transform.localScale = Vector3.one*.65f;
        var second = new GameObject("second GD draw",typeof(MeshFilter),typeof(MeshRenderer));
        var secondFilter = second.GetComponent<MeshFilter>();
        secondFilter.sharedMesh = mesh;
        second.GetComponent<Renderer>().sharedMaterial = material;
        second.transform.position = new Vector3(.48f,0,0);
        second.transform.localScale = Vector3.one*.65f;
        var other = second.AddComponent<HoGeometryDataOutlineCorrection>();
        Mesh reference = null;
        var colors = mesh.colors;
        try
        {
            other.Prepare();
            var halfWidth = data.Select(v => new Vector4(v.x,v.y,v.z,.5f)).ToArray();
            SetPreparedData(halfWidth,other);
            SetPreparedData(data);
            reference = Object.Instantiate(mesh);
            reference.colors = halfWidth.Select(v=>new Color(v.x,v.y,v.z,v.w)).ToArray();
            mesh.colors = data.Select(v=>new Color(v.x,v.y,v.z,v.w)).ToArray();
            secondFilter.sharedMesh = reference;
            material.SetFloat("_OutlineVertexColorMode",2);EffectMaterialUtility.Sync(material);
            var expected = Capture();
            // Both actual draws share a mesh and instanced material, but use different GD slots/widths.
            secondFilter.sharedMesh = mesh;
            // The reference draw temporarily swapped this producer's source mesh. Rebind before culling.
            other.Prepare();
            SetPreparedData(halfWidth,other);
            mesh.colors = colors;
            material.SetFloat("_OutlineVertexColorMode",3);EffectMaterialUtility.Sync(material);
            var actual = Capture();
            int changed = actual.Where((c,i)=>Mathf.Abs(c.r-expected[i].r)>.01f).Count();
            Require(changed==0 &&
                actual.Count(c=>c.r>.9f)>100 &&
                HoGeometryRendererBinding.GetManagedValue(renderer)!=HoGeometryRendererBinding.GetManagedValue(second.GetComponent<Renderer>()),
                $"Instancing-enabled draws sharing a mesh preserve different per-renderer GD widths ({changed} pixel differences)");
        }
        finally
        {
            Object.DestroyImmediate(second);
            if(reference != null)Object.DestroyImmediate(reference);
            mesh.colors = colors;
            subject.transform.localPosition = oldPosition;
            subject.transform.localRotation = oldRotation;
            subject.transform.localScale = oldScale;
            material.enableInstancing = false;
            GraphicsSettings.useScriptableRenderPipelineBatching = true;
            SetPreparedData(data);
        }
    }

    private static void ValidateSkin()
    {
        Object.DestroyImmediate(producer);
        Object.DestroyImmediate(renderer);
        Object.DestroyImmediate(subject.GetComponent<MeshFilter>());
        var skin = subject.AddComponent<SkinnedMeshRenderer>();
        var bone = new GameObject("GD bone").transform;
        bone.SetParent(subject.transform,false);
        mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0=0, weight0=1 },mesh.vertexCount).ToArray();
        mesh.bindposes = new[] { Matrix4x4.identity };
        skin.sharedMesh = mesh;
        skin.bones = new[] { bone };
        skin.rootBone = bone;
        skin.updateWhenOffscreen = true;
        skin.sharedMaterial = material;
        renderer = skin;
        producer = subject.AddComponent<HoGeometryDataOutlineCorrection>();
        Require(producer.Prepare(),"The production GD builder binds a SkinnedMeshRenderer");
        var data = HoGeometryDataOutlineCorrectionBuilder.Build(mesh);
        CompareToVertexColours(data,"GD works on skinned geometry");
        bone.localRotation = Quaternion.Euler(18,26,10);
        CompareToVertexColours(data,"Skinned GD follows the current deformed tangent frame");
    }

    private static void SetPreparedData(Vector4[] data,HoGeometryDataOutlineCorrection source=null)
    {
        source = source ?? producer;
        var field = typeof(HoGeometryDataOutlineCorrection).GetField("preparedMeshes",BindingFlags.Instance|BindingFlags.NonPublic);
        var entries = (IList)field.GetValue(source);
        var entry = entries[0];
        entry.GetType().GetField("data").SetValue(entry,data);
        HoOutlineDataRegistry.MarkDirty();
    }

    private static void CompareToVertexColours(Vector4[] data,string message,bool visible=true)
    {
        var colors = mesh.colors;
        mesh.colors = data.Select(v=>new Color(v.x,v.y,v.z,v.w)).ToArray();
        material.SetFloat("_OutlineVertexColorMode",2);EffectMaterialUtility.Sync(material);
        var expected = Capture();
        mesh.colors = colors;
        material.SetFloat("_OutlineVertexColorMode",3);EffectMaterialUtility.Sync(material);
        var actual = Capture();
        int changed = actual.Where((color,index)=>Mathf.Abs(color.r-expected[index].r)>.01f).Count();
        Require(changed == 0 && (!visible || actual.Count(c=>c.r>.9f)>50),message+$" ({changed} pixel differences)");
    }

    private static void CompareFallback(string message)
    {
        material.SetFloat("_OutlineVertexColorMode",0);
        material.SetFloat("_OutlineVertexWidth",0);EffectMaterialUtility.Sync(material);
        var expected = Capture();
        material.SetFloat("_OutlineVertexColorMode",3);
        material.SetFloat("_OutlineVertexWidth",4);EffectMaterialUtility.Sync(material);
        var actual = Capture();
        Require(actual.Where((color,index)=>Mathf.Abs(color.r-expected[index].r)>.01f).Count()==0 &&
            actual.Count(c=>c.r>.9f)>50,message);
    }

    private static Color[] Capture()
    {
        camera.Render();
        var saved = RenderTexture.active;
        RenderTexture.active = target;
        readback.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
        readback.Apply();
        RenderTexture.active = saved;
        return readback.GetPixels();
    }

    private static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException("FAILED: "+message);
        Checks.Add("PASS "+message);
    }
}
