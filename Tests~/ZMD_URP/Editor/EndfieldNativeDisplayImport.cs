using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Imports local, hash-bound original GPU LUT outputs without shipping original assets.</summary>
    public static class EndfieldNativeDisplayImport
    {
        public const string ProfileAsset = "Assets/EndfieldDisplay/OriginalDisplayCandidates.asset";
        const string Inputs = "ProjectSettings/EndfieldNativeDisplayInputs.json";
        const string OriginalPs = "66AAC75E9C301C392F8E44C432A0008CDC79AC1167F9D669E4EECF81406B3055";
        [Serializable] sealed class PinnedFile { public string path, sha256; }
        [Serializable] sealed class InputsDto { public string schema; public PinnedFile fixture; }
        [Serializable] sealed class Lut { public string path, sha256, format; public int width, height, bytes; }
        [Serializable] sealed class Fixture
        {
            public string candidate;
            public bool orientationControl;
            public Lut lut;
            public float[] exposure, lutParams, vignette1, vignette2, vignetteColor, split0, split1, split2;
        }
        [Serializable] sealed class Fixtures
        {
            public string schema, experiments, experimentsSha256, originalPixelShaderSha256;
            public bool bloomDisabled, exposureIsControlled, environmentWinnerObserved, originalGameFrame;
            public Fixture[] rows;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-display-import-v1", profileAsset = ProfileAsset, fixtureSha256;
            public bool passed, createdAssets, bloomDisabled = true, environmentWinnerObserved;
            public string boundary = "Two source-authored original GPU LUT candidates for native304 no-Bloom preview. Historical scene expected pixels are not imported or reused as current-scene references.";
            public string[] labels, lutSha256;
        }
        public static string Hash(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static void Require(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }
        static Vector4 Vec(float[] x) { Require(x?.Length == 4 && x.All(float.IsFinite), "Missing original float4."); return new Vector4(x[0], x[1], x[2], x[3]); }
        static bool Same(float[] a, float[] b) => Vec(a).Equals(Vec(b));

        [MenuItem("HoShader/Endfield/Prepare local original display candidates")]
        public static void PrepareMenu() => Prepare(null);

        public static void VerifySaved(EndfieldNativeDisplayProfile profile)
        {
            Require(profile != null && AssetDatabase.GetAssetPath(profile) == ProfileAsset, "Choose the hash-bound saved local display profile.");
            Require(Prepare(null) == profile, "Display profile identity changed.");
        }

        public static EndfieldNativeDisplayProfile Prepare(string output)
        {
            Require(File.Exists(Inputs), "Missing local " + Inputs + ". Supply a pinned original consumer fixture; no LUT is synthesized.");
            var input = JsonUtility.FromJson<InputsDto>(File.ReadAllText(Inputs));
            Require(input?.schema == "endfield-native-display-inputs-v1" && input.fixture != null, "Unexpected local display input schema.");
            Require(Hash(input.fixture.path) == input.fixture.sha256, "Original consumer fixture changed.");
            var fixtures = JsonUtility.FromJson<Fixtures>(File.ReadAllText(input.fixture.path));
            Require(fixtures?.schema == "endfield-original-post-consumer-fixtures-v1" && fixtures.originalPixelShaderSha256 == OriginalPs
                && fixtures.bloomDisabled && fixtures.exposureIsControlled && !fixtures.environmentWinnerObserved && !fixtures.originalGameFrame,
                "Expected the explicitly bounded original304 candidate fixture.");
            Require(Hash(fixtures.experiments) == fixtures.experimentsSha256, "Original experiment evidence changed.");
            string[] labels = { "CharInfo_Env", "Env_Migrated_CharInfo_Volume" };
            var rows = labels.Select(label => fixtures.rows.First(r => !r.orientationControl && r.candidate == label)).ToArray();
            var reference = rows[0];
            foreach (var row in rows)
            {
                var l = row.lut;
                Require(l != null && l.width == 1024 && l.height == 32 && l.bytes == 262144 && l.format == "R16G16B16A16_Float"
                    && File.ReadAllBytes(l.path).Length == l.bytes && Hash(l.path) == l.sha256, "Original GPU LUT identity changed.");
                Require(Same(row.exposure, reference.exposure) && Same(row.lutParams, reference.lutParams)
                    && Same(row.vignette1, reference.vignette1) && Same(row.vignette2, reference.vignette2)
                    && Same(row.vignetteColor, reference.vignetteColor) && Same(row.split0, reference.split0)
                    && Same(row.split1, reference.split1) && Same(row.split2, reference.split2), "Candidate changes more than the named LUT.");
            }
            Require(rows[0].lut.sha256 != rows[1].lut.sha256, "The two source LUT candidates must remain distinct.");
            var existing = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(ProfileAsset);
            var report = new Report { fixtureSha256 = input.fixture.sha256, labels = labels, lutSha256 = rows.Select(r => r.lut.sha256).ToArray() };
            if (existing != null)
            {
                Require(existing.fixtureSha256 == input.fixture.sha256 && existing.Validate(out _), "Refusing to replace an unknown display profile.");
                Require(existing.candidates.Select(c => c.label).SequenceEqual(labels), "Saved candidate identities changed.");
                for (int i = 0; i < rows.Length; i++) Require(existing.candidates[i].lutSha256 == rows[i].lut.sha256
                    && Hash(existing.candidates[i].lut.GetRawTextureData<byte>().ToArray()) == rows[i].lut.sha256, "Saved original LUT payload changed.");
                CheckVectors(existing, reference); report.passed = true; SaveReport(output, report); return existing;
            }
            Require(AssetDatabase.LoadMainAssetAtPath(ProfileAsset) == null, "An unknown asset occupies the display profile path.");
            string folder = Path.GetDirectoryName(ProfileAsset).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "EndfieldDisplay");
            string[] assets = labels.Select(x => folder + "/" + x + "_OriginalLut.asset").ToArray();
            foreach (string asset in assets) Require(AssetDatabase.LoadMainAssetAtPath(asset) == null && !File.Exists(asset), "Refusing to overwrite an existing LUT asset.");
            var created = new System.Collections.Generic.List<string>();
            EndfieldNativeDisplayProfile profile = null;
            try
            {
                profile = ScriptableObject.CreateInstance<EndfieldNativeDisplayProfile>();
                profile.name = "OriginalDisplayCandidates"; profile.fixtureSha256 = input.fixture.sha256;
                profile.inputEvidence = "Original GPU LutBuilder outputs pinned through " + input.fixture.path + " SHA256 " + input.fixture.sha256
                    + "; source-authored vignette; native304 no Bloom; explicit exposure1; neither candidate is asserted as the live winner.";
                profile.exposure = Vec(reference.exposure); profile.lutParams = Vec(reference.lutParams);
                profile.vignette1 = Vec(reference.vignette1); profile.vignette2 = Vec(reference.vignette2); profile.vignetteColor = Vec(reference.vignetteColor);
                profile.split0 = Vec(reference.split0); profile.split1 = Vec(reference.split1); profile.split2 = Vec(reference.split2);
                profile.candidates = new EndfieldNativeDisplayProfile.Candidate[2];
                for (int i = 0; i < 2; i++)
                {
                    var lut = new Texture2D(1024, 32, TextureFormat.RGBAHalf, false, true)
                    { name = labels[i] + "_OriginalLut", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    lut.LoadRawTextureData(File.ReadAllBytes(rows[i].lut.path)); lut.Apply(false, false);
                    AssetDatabase.CreateAsset(lut, assets[i]); created.Add(assets[i]);
                    profile.candidates[i] = new EndfieldNativeDisplayProfile.Candidate { label = labels[i], lut = lut, lutSha256 = rows[i].lut.sha256 };
                }
                Require(profile.Validate(out string reason), reason);
                AssetDatabase.CreateAsset(profile, ProfileAsset); created.Add(ProfileAsset); AssetDatabase.SaveAssets();
                report.createdAssets = true; report.passed = true; SaveReport(output, report); return profile;
            }
            catch
            {
                foreach (string asset in created.AsEnumerable().Reverse()) AssetDatabase.DeleteAsset(asset);
                if (profile != null && !EditorUtility.IsPersistent(profile)) Object.DestroyImmediate(profile);
                throw;
            }
        }
        static void CheckVectors(EndfieldNativeDisplayProfile p, Fixture r)
        {
            Require(p.exposure.Equals(Vec(r.exposure)) && p.lutParams.Equals(Vec(r.lutParams)) && p.vignette1.Equals(Vec(r.vignette1))
                && p.vignette2.Equals(Vec(r.vignette2)) && p.vignetteColor.Equals(Vec(r.vignetteColor)) && p.split0.Equals(Vec(r.split0))
                && p.split1.Equals(Vec(r.split1)) && p.split2.Equals(Vec(r.split2)), "Saved display parameter differs from its frozen source.");
        }
        static void SaveReport(string output, Report report)
        {
            if (string.IsNullOrWhiteSpace(output)) return;
            Directory.CreateDirectory(output);
            string file = Path.Combine(output, "native-display-import.json");
            Require(!File.Exists(file), "Preserve previous display import reports.");
            File.WriteAllText(file, JsonUtility.ToJson(report, true));
        }
    }
}
