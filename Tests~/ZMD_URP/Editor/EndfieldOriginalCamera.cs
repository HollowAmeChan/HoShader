using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldOriginalCamera
    {
#pragma warning disable 0649
        [Serializable] sealed class Inputs
        {
            public string schema, source, sha256, qualification, sourceCameraIdentity, sourceLookAtIdentity;
            public Vector3 position, lookAt;
            public float verticalFov, referenceAspect, maxVerticalFov, nearClip, farClip;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-isolated-source-camera-binding-v1", source, sha256, qualification, cameraIdentity, lookAtIdentity;
            public Vector3 sourcePosition, sourceLookAt, previewPosition, previewLookAt;
            public float fov16x9, fov4x3, fovPortrait, nearClip, farClip;
        }
#pragma warning restore 0649
        public static EndfieldSourceOverviewCamera Configure(GameObject actor, Camera camera, string results)
        {
            if (!EndfieldOriginalMaterials.Enabled) return null;
            const string path = "ProjectSettings/EndfieldCameraInputs.json";
            if (!File.Exists(path)) throw new FileNotFoundException("Original source camera contract required.", path);
            var d = JsonUtility.FromJson<Inputs>(File.ReadAllText(path));
            if (d == null || d.schema != "endfield-isolated-source-camera-v1" || string.IsNullOrEmpty(d.source) || !File.Exists(d.source))
                throw new InvalidDataException("Invalid original camera inputs.");
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(d.source))
            {
                string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                if (!string.Equals(actual, d.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Source camera evidence changed.");
            }
            var c = actor.AddComponent<EndfieldSourceOverviewCamera>();
            c.targetCamera = camera; c.sourceToPreview = EndfieldOriginalSkinningFrames.SourceToPreview;
            c.sourcePosition = d.position; c.sourceLookAt = d.lookAt;
            c.verticalFov = d.verticalFov; c.referenceAspect = d.referenceAspect; c.maxVerticalFov = d.maxVerticalFov;
            c.nearClip = d.nearClip; c.farClip = d.farClip; c.sourceEvidence = d.qualification + " SHA256=" + d.sha256;
            var report = new Report { source = d.source, sha256 = d.sha256, qualification = d.qualification,
                cameraIdentity = d.sourceCameraIdentity, lookAtIdentity = d.sourceLookAtIdentity,
                sourcePosition = d.position, sourceLookAt = d.lookAt,
                previewPosition = c.sourceToPreview.MultiplyPoint3x4(d.position), previewLookAt = c.sourceToPreview.MultiplyPoint3x4(d.lookAt),
                fov16x9 = c.EvaluateVerticalFov(16f / 9), fov4x3 = c.EvaluateVerticalFov(4f / 3), fovPortrait = c.EvaluateVerticalFov(9f / 16),
                nearClip = c.nearClip, farClip = c.farClip };
            if (Mathf.Abs(report.fov16x9 - 20) > 1e-4f || Mathf.Abs(report.fov4x3 - 26) > 1e-4f || Mathf.Abs(report.fovPortrait - 26) > 1e-4f)
                throw new InvalidDataException("Source camera aspect contract mismatch.");
            File.WriteAllText(Path.Combine(results, "source-camera-bindings.json"), JsonUtility.ToJson(report, true));
            return c;
        }
    }
}
