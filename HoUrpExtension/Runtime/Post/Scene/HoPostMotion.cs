using System;
using HoUrpExtension.AttributeComposite;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Motion is the displacement between two consecutive camera samples. No previous
    // color or per-object state is retained here. The pipeline owns the velocity.
    internal static class HoPostMotion
    {
        // Resolve the public surface schema once. A missing tag cannot match any identity.
        static int Tag(string name) => HoSemanticSchema.TryGetByName(name, out var tag) && (uint)tag.objectTagBit < 32u
            ? 1 << tag.objectTagBit : 0;
        internal static readonly int ProtectedTags = Tag("Face") | Tag("Eye");

        internal static HoPostInputs Inputs(HoPostLayer layer, in HoPostSample sample)
        {
            if (layer.materialOverride || layer.shaderOverride || layer.passIndex != 0)
                return HoPostInputs.None;
            var preview = Mathf.RoundToInt(layer.parameters1.w);
            if (preview == 1) return HoPostInputs.Preview | HoPostInputs.Motion;
            if (preview == 2) return HoPostInputs.Preview | HoPostInputs.FaceProtection;
            var p = layer.parameters0;
            if (!(sample.Scalar(layer, "shutterAngle", p.x) > 0) || !(sample.Scalar(layer, "maxLengthPx", p.z) > 0))
                return HoPostInputs.None;
            var inputs = HoPostInputs.Motion | HoPostInputs.CameraDepth;
            if (sample.Scalar(layer, "faceProtection", p.w) > 0) inputs |= HoPostInputs.FaceProtection;
            return inputs;
        }

        internal static double OutputStep(in HoPostClock clock, float overrideFps, float captureStep)
        {
            if (overrideFps > 0) return 1.0 / Mathf.Clamp(overrideFps, 1, 240);
            if (clock.frameDuration > 0) return clock.frameDuration;
            return captureStep > 0 ? captureStep : 1.0 / 30;
        }

        internal sealed class History
        {
            bool initialized;
            int frame, width, height;
            bool orthographic;
            uint cut;
            object epoch;
            double time, interval;

            // Two submissions of the same sample in one Unity frame see the same
            // vector. Seeking within that frame cannot advance Unity's previous pose.
            internal double Advance(int index, double seconds, object binding, uint cutVersion,
                int w, int h, bool ortho, double outputStep = 0, double gameStep = 0)
            {
                bool sameStream = initialized && cutVersion == cut && ReferenceEquals(binding, epoch) &&
                    width == w && height == h && orthographic == ortho;
                if (sameStream && index == frame && seconds == time) return interval;

                double delta = seconds - time;
                // A slow game frame is still a valid exposure. Only an independent
                // clock can jump while Unity is rendering consecutive frames.
                bool seek = binding != null && delta > Math.Max(.15, outputStep * 1.5) &&
                    Math.Abs(delta - gameStep) > .001;
                interval = sameStream && index == unchecked(frame + 1) && delta > 0 && !seek ? delta : 0;
                initialized = true;
                frame = index;
                width = w;
                height = h;
                orthographic = ortho;
                cut = cutVersion;
                epoch = binding;
                time = seconds;
                return interval;
            }
        }
    }
}
