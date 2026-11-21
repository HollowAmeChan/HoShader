using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Representation-boundary regression: material helpers already return B, while
// the native writer/consumer store sqrt(B) and square the sampled MRT2 value.
public static class WuwaSubsurfaceContractCheck
{
    [Serializable] class Report
    {
        public bool passed;
        public string scope, graphicsApi, unityVersion;
        public int cases;
        public float maxNativeRoundTripError, maxIndependentReferenceError, doubleDecodeWitnessDelta;
        public Vector3 eyeCapturedSubsurface;
    }

    [MenuItem("HoShader/WUWA/Validate Subsurface Representation Contract")]
    public static void Run()
    {
        const string output = "D:/WUWA_unpack/work/viewer-validation/subsurface-contract.json";
        try
        {
            var shader = Shader.Find("HoShader/WutheringWaves/URP/Character/ForwardRecovered");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("ForwardRecovered shader has an error.");
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/WuwaPreview/Editor/Validation/WuwaSubsurfaceContract.compute");
            if (!compute) throw new InvalidOperationException("Subsurface contract compute fixture is missing.");
            const int count = 4096;
            var cs = new Vector4[count]; var bs = new Vector4[count];
            var random = new System.Random(197);
            float Next() => (float)random.NextDouble();
            for (int i = 0; i < count; i++)
            {
                cs[i] = new Vector4(Next(), Next(), Next(), Next());
                bs[i] = new Vector4(Next(), Next(), Next(), 0);
            }
            // Captured Eye b5[93].rgb is .4; at S=.5, the .5*B
            // contribution is visible and distinguishes .4 from erroneous .16.
            cs[0] = new Vector4(.25f, .5f, .75f, .5f);
            bs[0] = new Vector4(.4f, .4f, .4f, 0);
            var forward = new Vector4[count]; var native = new Vector4[count]; var wrong = new Vector4[count];
            using (var color = new ComputeBuffer(count, 16))
            using (var subsurface = new ComputeBuffer(count, 16))
            using (var a = new ComputeBuffer(count, 16))
            using (var b = new ComputeBuffer(count, 16))
            using (var c = new ComputeBuffer(count, 16))
            {
                color.SetData(cs); subsurface.SetData(bs);
                int kernel = compute.FindKernel("CSMain");
                compute.SetInt("_Count", count); compute.SetBuffer(kernel, "_ColorShadow", color);
                compute.SetBuffer(kernel, "_Subsurface", subsurface); compute.SetBuffer(kernel, "_Forward", a);
                compute.SetBuffer(kernel, "_NativeRoundTrip", b); compute.SetBuffer(kernel, "_DoubleDecoded", c);
                compute.Dispatch(kernel, (count + 63) / 64, 1, 1);
                a.GetData(forward); b.GetData(native); c.GetData(wrong);
            }
            float maxRoundTrip = 0, maxReference = 0;
            for (int i = 0; i < count; i++)
            {
                var reference = Reference(cs[i], bs[i]);
                for (int channel = 0; channel < 3; channel++)
                {
                    maxRoundTrip = Mathf.Max(maxRoundTrip, Mathf.Abs(forward[i][channel] - native[i][channel]));
                    maxReference = Mathf.Max(maxReference, Mathf.Abs(forward[i][channel] - reference[channel]));
                }
            }
            float witness = Vector3.Distance(forward[0], wrong[0]);
            var report = new Report {
                passed = maxRoundTrip < 2e-6f && maxReference < 2e-6f && witness > .05f,
                scope = "Production native-lighting include; captured no-AO/mask=1/screen-rim=0 contract. This validates the subsurface representation boundary, not frame parity.",
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), unityVersion = Application.unityVersion,
                cases = count, maxNativeRoundTripError = maxRoundTrip, maxIndependentReferenceError = maxReference,
                doubleDecodeWitnessDelta = witness, eyeCapturedSubsurface = new Vector3(.4f, .4f, .4f)
            };
            Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, JsonUtility.ToJson(report, true));
            if (!report.passed) throw new InvalidOperationException("Subsurface representation regression failed.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output + ".failure.txt", error.ToString());
            Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // Independent reduction of native consumer 5da634325e406e1a lines 327–400
    // for the captured AO weight=0, screen mask=1, local lights=0 branch.
    static Vector3 Reference(Vector4 c, Vector4 b)
    {
        double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        double low = Smooth(2 * c.w), high = Smooth(2 * c.w - 1);
        var result = Vector3.zero;
        double[] environment = { .300000012, .405086040, .5 };
        for (int j = 0; j < 3; j++)
        {
            double color = c[j];
            double curve = Math.Max(((2.04040003 * color - .332399994)
                + (-4.79510021 * color + .641700029)) + (2.75519991 * color + .690299988), 1);
            double shadow = curve * environment[j] * (.699999988 + .300000012 * low) + .5 * b[j];
            result[j] = (float)(color * (shadow + (1 - shadow) * high));
        }
        return result;
    }
}
