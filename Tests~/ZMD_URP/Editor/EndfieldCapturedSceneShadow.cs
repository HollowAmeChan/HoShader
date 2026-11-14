using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Only the isolated project reads captured CB pools. No game data is bundled.</summary>
    public static class EndfieldCapturedSceneShadow
    {
        const string InputPath = "ProjectSettings/EndfieldCapturedSceneShadowInputs.json";
        [Serializable] public sealed class Window
        {
            public string capture, stage, pool, poolSha256, windowSha256;
            public int drawEvent, slot, firstConstant, numConstants;
        }
        [Serializable] public sealed class Inputs
        {
            public string schema, evidence, sourceReport, sourceReportSha256;
            public Window[] windows;
        }
        [Serializable] sealed class FileProof { public string path, sha256; }
        [Serializable] sealed class ProgramProof
        {
            public string passName, runtimePixelHash;
            public int shadowDataPixelRegister;
            public FileProof pixel, hlsl;
        }
        [Serializable] sealed class CaptureProof
        {
            public string capture, stage, passName, psHash, pool, poolSha256, windowSha256;
            public int drawEvent, slot, firstConstant, numConstants;
            public bool forcedSceneBranchTaken;
            public FileProof log;
        }
        [Serializable] sealed class SourceReport
        {
            public string schema, status;
            public ProgramProof[] sourcePrograms;
            public CaptureProof[] captures;
        }
        [Serializable] sealed class Observation
        {
            public Window source;
            public Vector4 directionalShadowParams, directionalShadowParams2;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-captured-forced-scene-shadow-import-v1";
            public string boundary = "Only the fully forced scene-shadow branch and directional strength are imported. Static Overview CPs, camera, lights and animation remain separate. Character-atlas G is not supplied by this data.";
            public Inputs inputs;
            public List<Observation> observations = new List<Observation>();
            public bool enabled;
        }

        public static bool Configure(EndfieldIlluminationProfile profile, string results)
        {
            if (!File.Exists(InputPath)) return false;
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var input = JsonUtility.FromJson<Inputs>(File.ReadAllText(InputPath));
            if (input?.schema != "endfield-captured-forced-scene-shadow-inputs-v1"
                || input.windows == null || input.windows.Length == 0 || string.IsNullOrWhiteSpace(input.evidence))
                throw new InvalidDataException("Invalid captured scene-shadow evidence DTO.");
            VerifyFile(input.sourceReport, input.sourceReportSha256);
            var source = JsonUtility.FromJson<SourceReport>(File.ReadAllText(input.sourceReport));
            string[] passes = { "ScreenSpaceShadowResolve", "ScreenSpaceShadowResolve_Character" };
            if (source?.schema != "endfield-shadow-next-readonly-review-v1"
                || source.status != "PASS_CAPTURED_FORCED_SCENE_BRANCH" || source.sourcePrograms?.Length != 2
                || source.captures == null || source.captures.Length != input.windows.Length
                || !source.sourcePrograms.Select(x => x.passName).OrderBy(x => x).SequenceEqual(passes.OrderBy(x => x)))
                throw new InvalidDataException("Expected complete source Resolve evidence report.");
            foreach (var program in source.sourcePrograms)
            {
                if (program.shadowDataPixelRegister != 3) throw new InvalidDataException("Resolve source ShadowData register changed.");
                VerifyFile(program.pixel.path, program.pixel.sha256); VerifyFile(program.hlsl.path, program.hlsl.sha256);
                ulong fnv = 0; foreach (byte b in File.ReadAllBytes(program.pixel.path)) unchecked { fnv = (fnv * 1099511628211UL) ^ b; }
                if (!string.Equals(fnv.ToString("x16"), program.runtimePixelHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Original Resolve pixel does not match recorded runtime identity.");
            }
            foreach (var group in source.captures.GroupBy(x => x.capture))
                if (!group.Select(x => x.passName).OrderBy(x => x).SequenceEqual(passes.OrderBy(x => x)))
                    throw new InvalidDataException("Each captured display state must include both distinct Resolve passes.");
            var report = new Report { inputs = input };
            var pools = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var matched = new HashSet<string>(StringComparer.Ordinal);
            var verifiedLogs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            float? visibility = null, strength = null;
            foreach (var window in input.windows)
            {
                // Exact screen Resolve pixel ShadowData layout, not a draw's
                // unrelated shared-pool origin or a metadata object-header offset.
                if (window.stage != "ps" || window.slot != 3 || window.firstConstant < 0
                    || window.numConstants < 36 || window.drawEvent <= 0)
                    throw new InvalidDataException("Expected actual screen Resolve PS b3 ShadowData window.");
                string key = window.capture + ":" + window.drawEvent + ":" + window.stage + ":" + window.slot;
                var rows = source.captures.Where(x => x.capture == window.capture && x.drawEvent == window.drawEvent
                    && x.stage == window.stage && x.slot == window.slot).ToArray();
                if (!matched.Add(key) || rows.Length != 1) throw new InvalidDataException("Duplicate or unproven Resolve draw.");
                var proof = rows[0];
                var programProof = source.sourcePrograms.SingleOrDefault(x => x.passName == proof.passName);
                if (programProof == null || proof.psHash != programProof.runtimePixelHash || !proof.forcedSceneBranchTaken
                    || proof.firstConstant != window.firstConstant || proof.numConstants != window.numConstants
                    || !SamePath(proof.pool, window.pool) || !SameHash(proof.poolSha256, window.poolSha256)
                    || !SameHash(proof.windowSha256, window.windowSha256))
                    throw new InvalidDataException("DTO window disagrees with actual source Resolve draw.");
                if (verifiedLogs.Add(proof.log.path)) VerifyFile(proof.log.path, proof.log.sha256);
                if (!pools.TryGetValue(window.pool, out var pool))
                {
                    VerifyFile(window.pool, window.poolSha256);
                    pool = File.ReadAllBytes(window.pool); pools.Add(window.pool, pool);
                }
                else if (!string.Equals(Hash(pool), window.poolSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Inconsistent captured pool identity.");
                int offset = checked(window.firstConstant * 16), length = checked(window.numConstants * 16);
                if ((long)offset + length > pool.LongLength) throw new InvalidDataException("Captured CB window exceeds pool.");
                var bytes = new byte[length]; Buffer.BlockCopy(pool, offset, bytes, 0, length);
                if (!string.Equals(Hash(bytes), window.windowSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Captured CB window SHA256 changed.");
                Vector4 p = Read(bytes, 34), p2 = Read(bytes, 35);
                if (!Finite(p.x) || !Finite(p2.z) || !Finite(p2.w) || p2.w < .99f)
                    throw new InvalidDataException("Only an observed, fully forced source scene-shadow branch is supported.");
                if (visibility.HasValue && (visibility.Value != p2.z || strength.Value != p.x))
                    throw new InvalidDataException("Captured display states disagree; do not combine them into one preview profile.");
                visibility = p2.z; strength = p.x;
                report.observations.Add(new Observation { source = window, directionalShadowParams = p, directionalShadowParams2 = p2 });
            }
            profile.nativeForcedSceneShadow = true;
            profile.forcedSceneShadowVisibility = visibility.Value;
            profile.directionalShadowStrength = strength.Value;
            profile.forcedSceneShadowEvidence = input.evidence + "; source report SHA256=" + input.sourceReportSha256;
            report.enabled = true;
            Directory.CreateDirectory(results);
            File.WriteAllText(Path.Combine(results, "captured-forced-scene-shadow-import.json"), JsonUtility.ToJson(report, true));
            return true;
        }

        static Vector4 Read(byte[] bytes, int register) => new Vector4(BitConverter.ToSingle(bytes, register * 16),
            BitConverter.ToSingle(bytes, register * 16 + 4), BitConverter.ToSingle(bytes, register * 16 + 8), BitConverter.ToSingle(bytes, register * 16 + 12));
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool SamePath(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool SameHash(string a, string b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
        static void VerifyFile(string path, string expected)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(expected) || !File.Exists(path)
                || !string.Equals(Hash(File.ReadAllBytes(path)), expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Captured evidence file missing or SHA256 changed: " + path);
        }
    }
}
