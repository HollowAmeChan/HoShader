using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class HairPlayerPixels : MonoBehaviour
{
    private IEnumerator Start()
    {
        yield return null;
        const int width = 192;
        const int height = 64;
        usingPixels = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var camera = GetComponent<Camera>();
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = usingPixels };
        RenderPipeline.SubmitRenderRequest(camera, request);
        var result = AsyncGPUReadback.Request(usingPixels);
        while (!result.done)
            yield return null;
        if (result.hasError)
        {
            Debug.LogError("Hair player readback failed");
            Application.Quit(2);
            yield break;
        }
        var colors = result.GetData<Color>();
        var left = colors[32 * width + 36];
        var hole = colors[32 * width + 86];
        var kept = colors[32 * width + 106];
        var right = colors[32 * width + 156];
        bool pass = left.r > 0.95f && left.g < 0.03f && left.b < 0.03f
            && hole.maxColorComponent < 0.03f
            && kept.g > 0.95f && kept.r < 0.03f && kept.b < 0.03f
            && right.r < 0.03f && right.g < 0.03f && Mathf.Abs(right.b - 0.5f) < 0.03f;
        if (pass)
            Debug.Log($"HAIR_PLAYER_PIXELS_OK {SystemInfo.graphicsDeviceType} {left} {hole} {kept} {right}");
        else
            Debug.LogError($"Hair player pixels differed {SystemInfo.graphicsDeviceType} {left} {hole} {kept} {right}");
        Application.Quit(pass ? 0 : 3);
    }

    private RenderTexture usingPixels;
}
