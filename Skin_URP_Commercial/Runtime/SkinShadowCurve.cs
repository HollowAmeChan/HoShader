using UnityEngine;

namespace HoShader.SkinURP
{
    public enum SkinDebugView
    {
        Lit, AO, Shadow, Input, Curve, Response, DirectDiffuse, IndirectDiffuse, Specular, DirectSpecular, IndirectSpecular, OilMask, Roughness, Rim, RimShadeMask
    }

    /// <summary>Material-embedded curve settings and a sibling LUT texture subasset. No runtime update.</summary>
    public sealed class SkinShadowCurve : ScriptableObject
    {
        public const int Resolution = 255;

        [SerializeField] private AnimationCurve curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [SerializeField] private Gradient gradient;
        [SerializeField, HideInInspector] private bool useCurve;
        [SerializeField, HideInInspector] private Texture2D lookupTexture;

        public AnimationCurve Curve { get { return curve; } set { curve = value; } }
        public bool UseCurve { get { return useCurve; } set { useCurve = value; } }
        public float Evaluate(float time)
        {
            if (useCurve) return Mathf.Clamp01(curve == null ? time : curve.Evaluate(time));
            Color color = Gradient.Evaluate(time);
            return Mathf.Clamp01(color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f);
        }
        public Gradient Gradient
        {
            get
            {
                if (gradient == null)
                {
                    gradient = new Gradient();
                    var keys = new GradientColorKey[8];
                    for (int i = 0; i < keys.Length; i++)
                    {
                        float t = i / 7f;
                        float v = Mathf.Clamp01(curve == null ? t : curve.Evaluate(t));
                        keys[i] = new GradientColorKey(new Color(v, v, v), t);
                    }
                    gradient.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                }
                return gradient;
            }
            set { gradient = value; }
        }
        public Texture2D LookupTexture { get { return lookupTexture; } set { lookupTexture = value; } }
    }
}
