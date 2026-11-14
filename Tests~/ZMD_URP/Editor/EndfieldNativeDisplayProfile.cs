using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local original-LUT candidates, never a claim about the active environment winner.</summary>
    public sealed class EndfieldNativeDisplayProfile : ScriptableObject
    {
        [Serializable] public sealed class Candidate
        {
            public string label, lutSha256;
            public Texture2D lut;
        }
        public Candidate[] candidates;
        public Vector4 exposure, lutParams, vignette1, vignette2, vignetteColor, split0, split1, split2;
        [TextArea] public string inputEvidence;
        public string fixtureSha256;

        public bool Validate(out string reason)
        {
            reason = "Expected two explicitly named original LUT candidates.";
            if (candidates == null || candidates.Length != 2) return false;
            foreach (var item in candidates)
            {
                reason = "Missing candidate identity or original linear FP16 LUT.";
                if (item == null || string.IsNullOrWhiteSpace(item.label) || item.lutSha256?.Length != 64 || item.lut == null
                    || item.lut.width != 1024 || item.lut.height != 32 || item.lut.mipmapCount != 1
                    || item.lut.graphicsFormat != GraphicsFormat.R16G16B16A16_SFloat
                    || item.lut.filterMode != FilterMode.Bilinear || item.lut.wrapMode != TextureWrapMode.Clamp) return false;
            }
            reason = "This preview route requires explicit native304 no-Bloom exposure1 / N32 / inactive-split parameters.";
            if (!exposure.Equals(new Vector4(1, 0, 0, 0)) || !lutParams.Equals(new Vector4(1f / 1024, 1f / 32, 31, 1))
                || !split0.Equals(new Vector4(1, 0, -.5f, -1)) || !split1.Equals(new Vector4(1, 1, 0, 0))
                || !split2.Equals(new Vector4(1, 1, 0, 0))) return false;
            foreach (var value in new[] { vignette1, vignette2, vignetteColor })
                for (int i = 0; i < 4; i++) if (!float.IsFinite(value[i])) { reason = "Nonfinite display parameter."; return false; }
            reason = "Missing hash-bound local input evidence.";
            if (fixtureSha256?.Length != 64 || string.IsNullOrWhiteSpace(inputEvidence)) return false;
            reason = "Original304 no-Bloom candidates; active environment is not selected by this profile.";
            return true;
        }
    }
}
