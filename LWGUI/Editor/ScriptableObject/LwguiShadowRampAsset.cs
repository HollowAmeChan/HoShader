using System;
using UnityEditor;
using UnityEngine;
using LWGUI.Runtime.LwguiGradient;

namespace LWGUI
{
    public enum ShadowRampSampling { Centers, Endpoints }
    public enum ShadowRampResponseEncoding { Color, Weights }

    // Authoring object is Editor-only. Materials store only its persistent texture subasset.
    public sealed class LwguiShadowRampAsset : ScriptableObject
    {
        public const string TextureName = "Shadow Ramp LUT";
        public const string WeightTextureName = "HoShadowResponse.Weights";
        [SerializeField] private LwguiGradient gradient = new LwguiGradient();
        [SerializeField, HideInInspector] private LwguiGradient savedGradient = new LwguiGradient();
        [SerializeField, HideInInspector] private Texture2D lookupTexture;
        [SerializeField, HideInInspector] private int resolution = 1024;
        [SerializeField, HideInInspector] private ShadowRampSampling sampling = ShadowRampSampling.Endpoints;
        [SerializeField, HideInInspector] private ShadowRampResponseEncoding responseEncoding;
        [SerializeField, HideInInspector] private string bakedFingerprint;

        public Texture2D LookupTexture => lookupTexture;
        public ShadowRampSampling Sampling => sampling;
        public ShadowRampResponseEncoding ResponseEncoding => responseEncoding;
        public int Resolution => resolution;
        public LwguiGradient ReadGradient() => ShadowRampStorage.Copy(gradient);
        public bool HasUnsavedChanges => ShadowRampStorage.Fingerprint(gradient) != ShadowRampStorage.Fingerprint(savedGradient);

        internal void Initialize(LwguiGradient value, int width, ShadowRampSampling mode, ShadowRampResponseEncoding encoding = ShadowRampResponseEncoding.Color)
        {
            gradient = ShadowRampStorage.Copy(value);
            savedGradient = ShadowRampStorage.Copy(value);
            resolution = Mathf.Clamp(width, 2, 16384);
            responseEncoding = encoding;
            sampling = encoding == ShadowRampResponseEncoding.Weights ? ShadowRampSampling.Endpoints : mode;
        }

        internal void SetGradient(LwguiGradient value) { gradient = ShadowRampStorage.Copy(value); Bake(); }
        internal void SaveGradient()
        {
            savedGradient = ShadowRampStorage.Copy(gradient);
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
            if (lookupTexture) AssetDatabase.SaveAssetIfDirty(lookupTexture);
        }
        internal void DiscardGradient() { gradient = ShadowRampStorage.Copy(savedGradient); Bake(); SaveGradient(); }

        public void Bake()
        {
            if (!AssetDatabase.Contains(this)) return;
            string path = AssetDatabase.GetAssetPath(this);
            string textureName = responseEncoding == ShadowRampResponseEncoding.Weights ? WeightTextureName : TextureName;
            string fingerprint = ShadowRampStorage.Fingerprint(gradient) + "/" + resolution + "/" + sampling + "/" + responseEncoding;
            if (lookupTexture && AssetDatabase.GetAssetPath(lookupTexture) == path && bakedFingerprint == fingerprint
                && lookupTexture.name == textureName
                && lookupTexture.width == resolution && lookupTexture.height == 1 && lookupTexture.format == TextureFormat.RGBAHalf
                && !lookupTexture.isDataSRGB && lookupTexture.wrapMode == TextureWrapMode.Clamp && lookupTexture.filterMode == FilterMode.Bilinear) return;
            if (!lookupTexture || AssetDatabase.GetAssetPath(lookupTexture) != path)
            {
                foreach (var candidate in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (candidate is Texture2D texture && (texture.name == TextureName || texture.name == WeightTextureName)) { lookupTexture = texture; break; }
                if (!lookupTexture || AssetDatabase.GetAssetPath(lookupTexture) != path)
                {
                    lookupTexture = new Texture2D(resolution, 1, TextureFormat.RGBAHalf, false, true)
                    { name = textureName, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(lookupTexture, this);
                }
            }
            if (lookupTexture.width != resolution || lookupTexture.height != 1 || lookupTexture.format != TextureFormat.RGBAHalf)
                lookupTexture.Reinitialize(resolution, 1, TextureFormat.RGBAHalf, false);
            var colors = new Color[resolution];
            for (int i = 0; i < colors.Length; ++i)
            {
                float t = sampling == ShadowRampSampling.Centers ? (i + .5f) / colors.Length : i / (float)(colors.Length - 1);
                colors[i] = gradient.Evaluate(t);
                for (int c = 0; c < 4; ++c)
                    if (float.IsNaN(colors[i][c]) || float.IsInfinity(colors[i][c]) || Mathf.Abs(colors[i][c]) > 65504)
                        throw new InvalidOperationException("Shadow ramp values must fit finite RGBAHalf.");
            }
            lookupTexture.wrapMode = TextureWrapMode.Clamp;
            lookupTexture.name = textureName;
            lookupTexture.filterMode = FilterMode.Bilinear;
            lookupTexture.anisoLevel = 0;
            lookupTexture.SetPixels(colors);
            lookupTexture.Apply(false, false);
            bakedFingerprint = fingerprint;
            EditorUtility.SetDirty(lookupTexture);
            EditorUtility.SetDirty(this);
        }

        private void OnValidate() => EditorApplication.delayCall += BakeIfReady;
        private void BakeIfReady() { if (this && !AssetDatabase.IsAssetImportWorkerProcess() && !EditorApplication.isCompiling && !EditorApplication.isUpdating) Bake(); }
    }

    [CustomEditor(typeof(LwguiShadowRampAsset))]
    internal sealed class LwguiShadowRampAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("gradient"), Localization.Content("Gradient"), true);
            if (serializedObject.ApplyModifiedProperties()) ((LwguiShadowRampAsset)target).Bake();
            var asset = (LwguiShadowRampAsset)target;
            using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField("LUT", asset.LookupTexture, typeof(Texture2D), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(Localization.Translate("Save"))) ShadowRampStorage.Save(asset.LookupTexture);
                if (GUILayout.Button(Localization.Translate("Discard"))) ShadowRampStorage.Discard(asset.LookupTexture);
            }
        }
    }
}
