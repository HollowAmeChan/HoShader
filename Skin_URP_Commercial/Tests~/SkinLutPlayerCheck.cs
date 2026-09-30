using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Test-only source. Copy to the disposable validation project's Assets (not Editor).
public sealed class SkinLutPlayerCheck : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--skin-lut-check") >= 0)
            new GameObject("Skin LUT Player Check").AddComponent<SkinLutPlayerCheck>();
    }

    private IEnumerator Start()
    {
        var target = new RenderTexture(960, 360, 24, RenderTextureFormat.ARGB32);
        target.Create();
        Camera.main.targetTexture = target;
        yield return null;
        yield return null;
        foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Material material = renderer.sharedMaterial;
            if (material == null || material.shader.name != "HoShader/Skin/URP/Skin") continue;
            Texture curve = material.GetTexture("_ShadowCurveLUT");
            Texture response = material.GetTexture("_SkinResponseLUT");
            if (curve == null || curve.width != 255 || response == null || response.height != 64 || !material.shader.isSupported)
            { Debug.LogError("SKINLUT PLAYER=FAIL missing built LUT/shader"); Application.Quit(1); yield break; }
        }
        for (int frame = 0; frame < 4; frame++)
        {
            RenderPipeline.SubmitRenderRequest(Camera.main, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            yield return null;
        }
        RenderTexture.active = target;
        var screenshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        screenshot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); screenshot.Apply();
        RenderTexture.active = null;
        int skinPixels = 0;
        foreach (Color pixel in screenshot.GetPixels())
            if (pixel.r > pixel.b * 1.15f && pixel.r > 0.15f) skinPixels++;
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../player-comparison.png"), screenshot.EncodeToPNG());
        if (skinPixels < 1000) { Debug.LogError("SKINLUT PLAYER=FAIL no rendered skin pixels"); Application.Quit(1); }
        else { Debug.Log("SKINLUT PLAYER=PASS skinPixels=" + skinPixels); Application.Quit(0); }
    }
}
