using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Only the recovered surface inputs of the selected Ardelia Fur program.</summary>
    internal static class EndfieldArdeliaFurInputs
    {
        [Serializable] sealed class Capture
        {
            public int index, bytes, byteOffset;
            public string stamp, window, sha256;
            public float mipBias, vfxTime;
        }
        [Serializable] sealed class Contract
        {
            public string schema, sourceBuild, characterId, material, runtimePS, sourcePS;
            public string materialManifestSHA256, textureManifestSHA256;
            public int selectedCapture;
            public Capture[] captures;
        }
        internal readonly struct Inputs
        {
            internal readonly float MipBias, VfxTime;
            internal readonly string Evidence;
            internal Inputs(float bias, float time, string evidence) { MipBias = bias; VfxTime = time; Evidence = evidence; }
        }

        internal static bool TryLoad(string actorRoot, out Inputs inputs)
        {
            inputs = default;
            string root = Path.Combine(actorRoot, "OriginalSurfaceInputs"), path = Path.Combine(root, "surface-inputs.json");
            if (!File.Exists(path)) return false;
            var contract = JsonUtility.FromJson<Contract>(File.ReadAllText(path));
            Require(contract != null && contract.schema == "endfield-ardelia-fur-surface-inputs-v1"
                && contract.sourceBuild == "20261016_66da2b09" && contract.characterId == "chr_0025_ardelia"
                && contract.material == "M_actor_ardelia_fur_02" && contract.runtimePS == "6c2a09200fc882b9"
                && contract.sourcePS == "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                && contract.selectedCapture == 2 && contract.captures?.Length == 3,
                "The Ardelia Fur surface contract is incomplete or belongs to another source variant.");
            Require(Hash(File.ReadAllBytes(Path.Combine(actorRoot, "material_properties.json"))) == contract.materialManifestSHA256
                && Hash(File.ReadAllBytes(Path.Combine(actorRoot, "OriginalTextures/unity_texture_payloads.json"))) == contract.textureManifestSHA256,
                "The Ardelia surface contract must be regenerated for these original material/texture manifests.");
            string[] stamps = { "025910", "025956", "030028" };
            string[] hashes = { "52b0c5c3e93b2ec4ed451ad15a9e1d6e3da47e618d3bb3a96484598c6250518d",
                "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6",
                "cf9a3f3ab0d9b0acd90fbd6badee39a40b13e7e3c9dc8e3dca5e51e60cb3b6cc" };
            for (int i = 0; i < 3; i++)
            {
                Capture capture = contract.captures[i];
                Require(capture != null && capture.index == i + 1 && capture.stamp == stamps[i]
                    && capture.window == "cb1-" + stamps[i] + ".bytes" && capture.sha256 == hashes[i]
                    && capture.byteOffset == 66048 && capture.bytes == 3328, "Captured surface CB identity changed.");
                byte[] window = File.ReadAllBytes(Path.Combine(root, capture.window));
                Require(window.Length == 3328 && Hash(window) == hashes[i], "Captured surface CB bytes changed.");
                float bias = BitConverter.ToSingle(window, 26 * 16), time = BitConverter.ToSingle(window, 105 * 16 + 12);
                Require(bias == -1 && bias == capture.mipBias && float.IsFinite(time) && time == capture.vfxTime,
                    "Captured source bias/time does not match its original CB window.");
                if (capture.index == contract.selectedCapture)
                    inputs = new Inputs(bias, time, "Ardelia capture2 025956 draw110 PS 6c2a09200fc882b9; CB1 physical66048/3328 SHA256 "
                        + hashes[i] + "; row26.x mip bias and row105.w absolute VFX phase. Fixed captured phase, not animation timing.");
            }
            return true;
        }

        internal static void Configure(GameObject actor, string actorRoot)
        {
            if (!TryLoad(actorRoot, out Inputs inputs)) return;
            var fur = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(r => r.name == "S_actor_ardelia_fur_01_lod0");
            Require(fur.sharedMaterials.Length == 2 && fur.sharedMaterials[1] != null
                && fur.sharedMaterials[1].IsKeywordEnabled("_CHARACTER_FUR"), "Publish only the audited two-slot Ardelia Fur renderer.");
            var publisher = actor.GetComponent<EndfieldSurfaceInputsPublisher>() ?? actor.AddComponent<EndfieldSurfaceInputsPublisher>();
            publisher.targetRenderers = new Renderer[] { fur };
            publisher.nativeMipBiasEnabled = publisher.nativeVfxTimeEnabled = true;
            publisher.nativeMipBias = inputs.MipBias; publisher.nativeVfxTime = inputs.VfxTime;
            publisher.nativeMipBiasEvidence = publisher.nativeVfxTimeEvidence = inputs.Evidence;
            publisher.enabled = true; publisher.Apply(); EditorUtility.SetDirty(publisher);
        }

        static string Hash(byte[] bytes) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void Require(bool valid, string reason) { if (!valid) throw new InvalidDataException(reason); }
    }
}
