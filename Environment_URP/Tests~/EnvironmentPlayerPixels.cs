using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class EnvironmentPlayerPixels : MonoBehaviour
{
    public MeshRenderer OutlineSubject;
    const int Width = 192;
    const int Height = 96;

    IEnumerator Start()
    {
        yield return null;
        var camera = GetComponent<Camera>();
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        RenderPipeline.SubmitRenderRequest(camera, request);
        var readback = AsyncGPUReadback.Request(target);
        while (!readback.done) yield return null;
        if (readback.hasError)
        {
            Debug.LogError("Environment Player could not read the camera target.");
            Destroy(target);
            Application.Quit(2);
            yield break;
        }

        var colors = readback.GetData<Color>();
        Color blue = colors[48 * Width + 53];
        Color hole = colors[48 * Width + 129];
        Color red = colors[48 * Width + 149];
        int outline = 0;
        for (int y = 20; y < 77; ++y)
        for (int x = 24; x < 84; ++x)
        {
            Color sample = colors[y * Width + x];
            if (sample.g > 0.4f && sample.r < 0.04f && sample.b < 0.04f)
                ++outline;
        }
        Color outer = colors[48 * Width + 79];
        bool fullReception = OutlineSubject.sharedMaterial.GetFloat("_HoRPShadowMode") == 2
            && !OutlineSubject.sharedMaterial.IsKeywordEnabled("_ENVIRONMENT_HO_SHADOWS");
        bool passed = blue.b > 0.2f && blue.r < 0.04f && blue.g < 0.04f
            && hole.maxColorComponent < 0.04f
            && red.r > 0.2f && red.g < 0.04f && red.b < 0.04f
            && outer.g > 0.4f && outline > 450 && fullReception;

        string[] arguments = System.Environment.GetCommandLineArgs();
        int evidenceArgument = Array.IndexOf(arguments, "-environmentPlayerEvidence");
        if (evidenceArgument >= 0 && evidenceArgument + 1 < arguments.Length)
        {
            WriteEvidence(arguments[evidenceArgument + 1], colors.ToArray());
        }
        Destroy(target);

        string result = $"{SystemInfo.graphicsDeviceType} opaque={blue} cutoutHole={hole} cutoutSolid={red} outer={outer} outlinePixels={outline} fullReception={fullReception}";
        if (passed)
            Debug.Log("ENVIRONMENT_PLAYER_PIXELS_OK " + result);
        else
            Debug.LogError("Environment Player pixels differed: " + result);
        Application.Quit(passed ? 0 : 3);
    }

    static void WriteEvidence(string path, Color[] pixels)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using var output = File.Create(path);
        byte[] header = System.Text.Encoding.ASCII.GetBytes($"P6\n{Width} {Height}\n255\n");
        output.Write(header, 0, header.Length);
        byte[] row = new byte[Width * 3];
        for (int y = Height - 1; y >= 0; --y)
        {
            for (int x = 0; x < Width; ++x)
            {
                Color32 gamma = pixels[y * Width + x].gamma;
                row[x * 3] = gamma.r;
                row[x * 3 + 1] = gamma.g;
                row[x * 3 + 2] = gamma.b;
            }
            output.Write(row, 0, row.Length);
        }
    }
}
