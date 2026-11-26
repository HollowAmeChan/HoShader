#if HO_HAS_SHADOW_RAMP
using System;
using UnityEditor;
using UnityEngine;
using LWGUI;
using LWGUI.Runtime.LwguiGradient;
using Object = UnityEngine.Object;

namespace HoShader.SkinURP.Editor
{
    // Keeps the scalar curve and its RHalf LUT inside each original material asset.
    internal static class SkinShadowRampProvider
    {
        [InitializeOnLoadMethod]
        private static void Register()
        {
            ShadowRampStorage.Register(Resolve);
            ShadowRampStorage.RegisterLibrary("SkinCurve", "Assets/HoShadowCurves/SkinCurve");
        }

        private static IShadowRampSource Resolve(Texture2D texture)
        {
            var owner = SkinLutAssets.FindCurve(texture);
            return owner != null ? new Source(owner) : null;
        }

        private static AnimationCurve CopyCurve(AnimationCurve curve) => curve == null
            ? AnimationCurve.Linear(0, 0, 1, 1)
            : new AnimationCurve(curve.keys) { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };

        private sealed class Source : IShadowRampSource, IShadowRampAssignmentSource, IShadowRampUndoSource
        {
            private readonly SkinShadowCurve owner;
            public Source(SkinShadowCurve owner) { this.owner = owner; }
            public Object Owner => owner;
            public Texture2D Texture => owner.LookupTexture;
            public bool Editable => ShadowRampStorage.CanWrite(owner);

            public LwguiGradient ReadGradient()
            {
                var result = new LwguiGradient();
                AnimationCurve curve;
                if (owner.UseCurve) curve = CopyCurve(owner.Curve);
                else
                {
                    // The old Gradient remains untouched until an explicit edit. Its baked half values
                    // are the exact visible scalar response, including any perceptual gradient mode.
                    var pixels = Texture.GetPixels();
                    var keys = new Keyframe[Texture.width];
                    for (int i = 0; i < keys.Length; ++i)
                    {
                        float previous = pixels[Mathf.Max(0, i - 1)].r;
                        float next = pixels[Mathf.Min(keys.Length - 1, i + 1)].r;
                        float incoming = i == 0 ? 0 : (pixels[i].r - previous) * (keys.Length - 1);
                        float outgoing = i == keys.Length - 1 ? 0 : (next - pixels[i].r) * (keys.Length - 1);
                        keys[i] = new Keyframe(i / (float)(keys.Length - 1), pixels[i].r, incoming, outgoing);
                    }
                    curve = new AnimationCurve(keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever };
                }
                for (int channel = 0; channel < 3; ++channel) result.rawCurves[channel] = CopyCurve(curve);
                result.rawCurves[3] = AnimationCurve.Linear(0, 1, 1, 1);
                return result;
            }

            public void WriteGradient(LwguiGradient gradient)
            {
                owner.Curve = CopyCurve(gradient.redCurve);
                owner.UseCurve = true;
                SkinLutAssets.BakeCurve(owner);
            }

            public void Save()
            {
                AssetDatabase.SaveAssetIfDirty(owner);
                AssetDatabase.SaveAssetIfDirty(Texture);
            }

            public void RebuildAfterUndo() => SkinLutAssets.BakeCurve(owner);

            public bool Assign(MaterialProperty property, Texture2D selected)
            {
                if (!selected) return true; // The scalar lookup is owned by each material, so it cannot be detached.
                var gradient = ShadowRampStorage.Read(selected, ShadowRampSampling.Endpoints);
                if (gradient == null) return true;
                Undo.SetCurrentGroupName("Use Skin Shadow Ramp");
                Undo.RecordObjects(property.targets, "Use Skin Shadow Ramp");
                foreach (Object target in property.targets)
                {
                    var material = target as Material;
                    var resident = SkinLutAssets.MaterialCurve(material);
                    if (resident == null || !ShadowRampStorage.CanWrite(resident)) continue;
                    var source = new Source(resident);
                    Undo.RecordObjects(new Object[] { resident, resident.LookupTexture }, "Use Skin Shadow Ramp");
                    source.WriteGradient(gradient);
                    SkinMaterialUtility.ValidateMaterial(material);
                }
                return true;
            }
        }
    }
}
#endif
