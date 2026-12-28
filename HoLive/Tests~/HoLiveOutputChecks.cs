using System;
using HoLive;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Run in a disposable GPU host using the same Renderer as the show.</summary>
public static class HoLiveOutputChecks
{
    static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Debug.Log("[HoLive output] " + label);
    }

    public static void Run()
    {
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Requires a batch editor with graphics");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ShaderUtil.allowAsyncCompilation = false;
        var root = new GameObject("Temporary HoLive test");
        try
        {
            CheckVolume(root);
            Camera CameraFor(string label, float depth)
            {
                var camera = new GameObject(label).AddComponent<Camera>();
                camera.transform.SetParent(root.transform);
                camera.depth = depth;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.cullingMask = 0;
                camera.backgroundColor = Color.red;
                camera.allowMSAA = false;
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.volumeLayerMask = 0;
                return camera;
            }
            var source = CameraFor("Full sensor", 0);
            var display = CameraFor("Display", 1);
            display.backgroundColor = Color.green;
            display.enabled = false;
            CheckAtlas(source);
            CheckDisplay(source, display);
            Debug.Log("[HoLive output] Passed");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void CheckDisplay(Camera program, Camera screen)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hollow.holive/Runtime/Output/HoProgramFrame.shader");
        Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Fit shader available");
        var material = new Material(shader);
        var dest = RenderTexture.GetTemporary(320, 180, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var pixels = new Texture2D(320, 180, TextureFormat.RGB24, false);
        var prev = RenderTexture.active;
        using var output = new HoLiveProgramOutput();
        try
        {
            Rect original = program.rect = new Rect(.1f, .1f, .8f, .8f);
            Check(output.Present(program, screen, material, 320, 120) && screen.enabled, "Take program output");
            var image = output.Image;
            Check(image && output.Present(program, screen, material, 320, 120) && output.Image == image, "Reuse same sensor");
            RenderPipeline.SubmitRenderRequest(program, new UniversalRenderPipeline.StandardRequest { destination = image });
            RenderPipeline.SubmitRenderRequest(screen, new UniversalRenderPipeline.StandardRequest { destination = dest });
            RenderTexture.active = dest;
            pixels.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
            RenderTexture.active = prev;
            Color center = pixels.GetPixel(160, 90);
            Check(output.Presentations == 1 && center.r > .8f && center.g < .1f &&
                pixels.GetPixel(160, 4).maxColorComponent < .05f && pixels.GetPixel(160, 176).maxColorComponent < .05f,
                "Program color and both frame bars");
            Check(output.Present(program, screen, material, 240, 120) && output.Image.width == 240, "Resize sensor");
            output.Dispose();
            Check(!screen.enabled && !program.targetTexture && program.rect == original, "Restore original camera");
            Check(output.Present(program, screen, material, 160, 90), "Reacquire output");
            program.targetTexture = dest;
            Check(!output.Present(program, screen, material, 160, 90) && !screen.enabled &&
                program.targetTexture == dest && !output.Image, "Respect an external target");
            program.targetTexture = null;
            screen.depth = program.depth;
            Check(!output.Present(program, screen, material, 160, 90), "Reject invalid camera order");
        }
        finally
        {
            output.Dispose();
            program.targetTexture = null;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(dest);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(material);
        }
    }

    static void CheckVolume(GameObject root)
    {
        var volume = root.AddComponent<Volume>();
        var previous = ScriptableObject.CreateInstance<VolumeProfile>();
        var foreign = ScriptableObject.CreateInstance<VolumeProfile>();
        var source = previous.Add<ColorAdjustments>();
        source.postExposure.Override(1.25f);
        volume.profile = previous;
        using var lease = new HoLiveVolumeLease();
        try
        {
            var working = lease.Bind(volume);
            Check(lease.Attached && working && working != previous && working == lease.Bind(volume), "Temporary instance");
            Check(working.TryGet<ColorAdjustments>(out var copy) && copy != source, "Isolated component");
            copy.postExposure.Override(3);
            lease.Dispose();
            Check(volume.profile == previous && source.postExposure.value == 1.25f, "Restore prior instance");
            lease.Bind(volume);
            volume.profile = foreign;
            lease.Dispose();
            Check(volume.profile == foreign, "Keep later profile installed by someone else");
        }
        finally
        {
            lease.Dispose();
            volume.profile = null;
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(previous);
            Object.DestroyImmediate(foreign);
        }
    }

    static void CheckAtlas(Camera camera)
    {
        var fragment = new HoFlareFragment { tint = Color.white, size = Vector2.one, scale = .1f };
        var profile = new HoFlareProfile
        {
            scale = 1, multiply = true, angle = 90, angleFade = true, fragments = new[] { fragment }
        };
        var store = new HoFlareAtlas.Quad[1];
        int Append(Vector3 forward, int index) =>
            HoFlareAtlas.Append(camera, profile, 0, Vector3.forward * 2, forward, Color.white, 2, store, index);
        Check(Append(Vector3.back, 0) == 1 && Mathf.Approximately(store[0].extent.x, 0) &&
            Mathf.Approximately(store[0].extent.z, .2f), "One centered quad with a source scale");
        Check(Append(Vector3.forward, 0) == 0 && Append(Vector3.back, 1) == 0, "Angle and capacity gates");
    }
}