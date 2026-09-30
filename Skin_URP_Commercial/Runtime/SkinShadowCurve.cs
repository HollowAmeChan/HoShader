using UnityEngine;

namespace HoShader.SkinURP
{
    public enum SkinDebugView
    {
        Lit, AO, Shadow, Input, Curve, Response, DirectDiffuse, IndirectDiffuse, Specular
    }

    /// <summary>Authoring data and its persistent, build-referenced curve texture. No runtime update.</summary>
    public sealed class SkinShadowCurve : ScriptableObject
    {
        public const int Resolution = 255;

        [SerializeField] private AnimationCurve curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [SerializeField, HideInInspector] private Texture2D lookupTexture;

        public AnimationCurve Curve { get { return curve; } set { curve = value; } }
        public Texture2D LookupTexture { get { return lookupTexture; } set { lookupTexture = value; } }
    }
}
