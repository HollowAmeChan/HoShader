using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LWGUI.Runtime.LwguiGradient;
using Object = UnityEngine.Object;

namespace LWGUI
{
    public interface IShadowRampSource
    {
        Object Owner { get; }
        Texture2D Texture { get; }
        bool Editable { get; }
        LwguiGradient ReadGradient();
        void WriteGradient(LwguiGradient gradient);
        void Save();
    }

    public interface IShadowRampAssignmentSource
    {
        bool Assign(MaterialProperty property, Texture2D selected);
    }

    // Optional semantic metadata for external owners; existing adapters remain source-compatible.
    public interface IShadowRampEncodingSource
    {
        ShadowRampResponseEncoding ResponseEncoding { get; }
    }

    public interface IShadowRampUndoSource
    {
        void RebuildAfterUndo();
    }

    // Asset owners register only an adapter. Their shaders and authoring data do not depend on this Editor GUI.
    [InitializeOnLoad]
    public static class ShadowRampStorage
    {
        private static readonly List<Func<Texture2D, IShadowRampSource>> Providers = new();
        private static readonly Dictionary<string, string[]> Libraries = new(StringComparer.Ordinal);
        private static readonly Dictionary<int, LwguiGradient> Saved = new();
        private static readonly Dictionary<int, IShadowRampSource> Edited = new();
        private static readonly Dictionary<string, LwguiGradient> Previews = new();
        private static readonly Dictionary<int, (int dirty, LwguiGradient gradient)> Display = new();

        static ShadowRampStorage() { Undo.undoRedoPerformed += RebuildAfterUndo; EditorApplication.projectChanged += () => { Previews.Clear(); Display.Clear(); }; }
        public static void Register(Func<Texture2D, IShadowRampSource> resolver) { if (resolver != null && !Providers.Contains(resolver)) Providers.Add(resolver); }
        public static void RegisterLibrary(string key, params string[] roots) => Libraries[key] = roots ?? Array.Empty<string>();
        public static string[] LibraryRoots(string key) => (Libraries.TryGetValue(key ?? "", out var paths) ? paths : Array.Empty<string>()).Where(AssetDatabase.IsValidFolder).Distinct().ToArray();
        // Search bounded library folders by ownership, not one provider's ScriptableObject type.
        public static Texture2D[] FindTextures(string[] roots, ShadowRampSampling mode)
        {
            var validRoots = (roots ?? Array.Empty<string>()).Where(p => !string.IsNullOrEmpty(p) && AssetDatabase.IsValidFolder(p))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (validRoots.Length == 0) return Array.Empty<Texture2D>();
            var paths = AssetDatabase.FindAssets("", validRoots).Select(AssetDatabase.GUIDToAssetPath)
                .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal);
            return paths.Where(path =>
                {
                    Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    return type != null && (typeof(Texture2D).IsAssignableFrom(type)
                        || typeof(ScriptableObject).IsAssignableFrom(type) || typeof(Material).IsAssignableFrom(type));
                })
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Texture2D>()
                .Where(t => t.width > 1 && t.height <= 16 && ReadForDisplay(t, mode) != null)
                .Distinct().ToArray();
        }

        public static bool CanWrite(Object owner) => owner && AssetDatabase.GetAssetPath(owner).StartsWith("Assets/", StringComparison.Ordinal) && AssetDatabase.IsOpenForEdit(owner);
        public static ShadowRampResponseEncoding GetEncoding(Texture2D texture)
        {
            if (!texture) return ShadowRampResponseEncoding.Color;
            if (TryGetSource(texture, out var source) && source is IShadowRampEncodingSource encoded) return encoded.ResponseEncoding;
            return texture.name == LwguiShadowRampAsset.WeightTextureName ? ShadowRampResponseEncoding.Weights : ShadowRampResponseEncoding.Color;
        }
        public static ShadowRampSampling ResolveSampling(Texture2D texture, ShadowRampSampling nativeSampling) =>
            GetEncoding(texture) == ShadowRampResponseEncoding.Weights ? ShadowRampSampling.Endpoints : nativeSampling;

        public static bool TryGetSource(Texture2D texture, out IShadowRampSource source)
        {
            source = null;
            if (!texture) return false;
            string path = AssetDatabase.GetAssetPath(texture);
            if (!string.IsNullOrEmpty(path))
            {
                var asset = AssetDatabase.LoadAllAssetsAtPath(path).OfType<LwguiShadowRampAsset>().FirstOrDefault(a => a.LookupTexture == texture);
                if (asset) { source = new NativeSource(asset); return true; }
            }
            foreach (var provider in Providers)
            {
                source = provider(texture);
                if (source != null) return true;
            }
            return false;
        }

        public static LwguiGradient Copy(LwguiGradient source)
        {
            var result = new LwguiGradient();
            for (int c = 0; c < 4; ++c)
            {
                var original = source?.rawCurves[c] ?? LwguiGradient.defaultCurve;
                result.rawCurves[c] = new AnimationCurve(original.keys) { preWrapMode = original.preWrapMode, postWrapMode = original.postWrapMode };
            }
            return result;
        }
        public static string Fingerprint(LwguiGradient gradient) => JsonUtility.ToJson(gradient);
        public static bool CanEdit(Texture2D texture) => TryGetSource(texture, out var source) && source.Editable && CanWrite(source.Owner);
        public static bool IsDirty(Texture2D texture)
        {
            if (!TryGetSource(texture, out var source)) return false;
            if (source.Owner is LwguiShadowRampAsset native) return native.HasUnsavedChanges;
            return Saved.TryGetValue(texture.GetInstanceID(), out var value) && Fingerprint(source.ReadGradient()) != Fingerprint(value);
        }
        public static LwguiGradient Read(Texture2D texture, ShadowRampSampling mode)
        {
            if (!texture) return null;
            mode = ResolveSampling(texture, mode);
            if (TryGetSource(texture, out var source)) return Copy(source.ReadGradient());
            string path = AssetDatabase.GetAssetPath(texture);
            string key = texture.GetInstanceID() + "/" + (string.IsNullOrEmpty(path) ? "transient" : AssetDatabase.GetAssetDependencyHash(path).ToString()) + "/" + mode;
            if (Previews.TryGetValue(key, out var cached)) return Copy(cached);
            var gradient = FromTexture(texture, mode);
            if (gradient != null) Previews[key] = gradient;
            return gradient == null ? null : Copy(gradient);
        }
        internal static LwguiGradient ReadForDisplay(Texture2D texture, ShadowRampSampling mode)
        {
            if (!texture) return null;
            mode = ResolveSampling(texture, mode);
            if (TryGetSource(texture, out var source))
            {
                int key = texture.GetInstanceID(), dirty = EditorUtility.GetDirtyCount(source.Owner);
                if (Display.TryGetValue(key, out var entry) && entry.dirty == dirty) return entry.gradient;
                var gradient = Copy(source.ReadGradient());
                Display[key] = (dirty, gradient);
                return gradient;
            }
            string path = AssetDatabase.GetAssetPath(texture);
            string cacheKey = texture.GetInstanceID() + "/" + (string.IsNullOrEmpty(path) ? "transient" : AssetDatabase.GetAssetDependencyHash(path).ToString()) + "/" + mode;
            if (Previews.TryGetValue(cacheKey, out var cached)) return cached;
            var value = FromTexture(texture, mode);
            if (value != null) Previews[cacheKey] = value;
            return value;
        }
        public static void Apply(Texture2D texture, LwguiGradient gradient)
        {
            if (!TryGetSource(texture, out var source) || !source.Editable || !CanWrite(source.Owner)) return;
            int key = texture.GetInstanceID();
            ValidateFinite(gradient, texture.width);
            if (!Saved.ContainsKey(key)) Saved[key] = Copy(source.ReadGradient());
            Undo.RecordObjects(new Object[] { source.Owner, source.Texture }.Where(o => o).ToArray(), "Edit Shadow Ramp");
            source.WriteGradient(Copy(gradient));
            Edited[key] = source;
            Display.Remove(key);
        }
        public static void Save(Texture2D texture)
        {
            if (!TryGetSource(texture, out var source) || !source.Editable || !CanWrite(source.Owner)) return;
            Undo.RecordObject(source.Owner, "Save Shadow Ramp");
            source.Save();
            Saved[texture.GetInstanceID()] = Copy(source.ReadGradient());
            Display.Remove(texture.GetInstanceID());
        }
        public static void Discard(Texture2D texture)
        {
            if (!TryGetSource(texture, out var source) || !source.Editable || !CanWrite(source.Owner)) return;
            Undo.RecordObjects(new Object[] { source.Owner, source.Texture }.Where(o => o).ToArray(), "Discard Shadow Ramp");
            if (source.Owner is LwguiShadowRampAsset native) native.DiscardGradient();
            else if (Saved.TryGetValue(texture.GetInstanceID(), out var value)) { source.WriteGradient(Copy(value)); source.Save(); }
            Saved[texture.GetInstanceID()] = Copy(source.ReadGradient());
            Display.Remove(texture.GetInstanceID());
        }

        public static LwguiShadowRampAsset Create(string path, LwguiGradient gradient, int width, ShadowRampSampling mode)
            => CreateAsset(path, gradient, width, mode, ShadowRampResponseEncoding.Color);

        public static LwguiShadowRampAsset CreateWeighted(string path, LwguiGradient gradient, int width, ShadowRampSampling mode = ShadowRampSampling.Endpoints)
            => CreateAsset(path, gradient, width, mode, ShadowRampResponseEncoding.Weights);

        private static LwguiShadowRampAsset CreateAsset(string path, LwguiGradient gradient, int width, ShadowRampSampling mode, ShadowRampResponseEncoding encoding)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || AssetDatabase.LoadMainAssetAtPath(path))
                throw new ArgumentException("Create a shadow ramp at a new .asset path under Assets.");
            ValidateFinite(gradient, Mathf.Clamp(width, 2, 16384));
            var asset = ScriptableObject.CreateInstance<LwguiShadowRampAsset>();
            asset.name = System.IO.Path.GetFileNameWithoutExtension(path);
            asset.Initialize(gradient, width, mode, encoding);
            AssetDatabase.CreateAsset(asset, path);
            asset.Bake();
            asset.SaveGradient();
            return asset;
        }
        public static LwguiShadowRampAsset Clone(Texture2D texture, string path, ShadowRampSampling mode)
        {
            mode = ResolveSampling(texture, mode);
            var gradient = Read(texture, mode);
            if (gradient == null) throw new InvalidOperationException("Only one-dimensional ramp textures can be cloned as curves.");
            return CreateAsset(path, gradient, texture.width, mode, GetEncoding(texture));
        }

        public static Texture2D ResolveTexture(Object value)
        {
            if (value is Texture2D texture) return texture;
            if (value is LwguiShadowRampAsset native) return native.LookupTexture;
            if (!(value is ScriptableObject)) return null;
            string path = AssetDatabase.GetAssetPath(value);
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture2D>().FirstOrDefault(t => TryGetSource(t, out var owner) && owner.Owner == value);
        }

        public static LwguiGradient FromTexture(Texture2D texture, ShadowRampSampling mode)
        {
            if (!texture || texture.width < 2 || texture.height > 16) return null;
            mode = ResolveSampling(texture, mode);
            Color[] values;
            if (texture.isReadable)
            {
                values = texture.GetPixels();
                if (texture.isDataSRGB && QualitySettings.activeColorSpace == ColorSpace.Linear)
                    for (int i = 0; i < values.Length; ++i) values[i] = values[i].linear;
            }
            else
            {
                var previous = RenderTexture.active;
                bool oldSrgb = GL.sRGBWrite;
                var buffer = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                var readback = new Texture2D(texture.width, texture.height, TextureFormat.RGBAFloat, false, true);
                try
                {
                    GL.sRGBWrite = false;
                    Graphics.Blit(texture, buffer);
                    RenderTexture.active = buffer;
                    readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                    readback.Apply(false, false);
                    values = readback.GetPixels();
                }
                finally { RenderTexture.active = previous; GL.sRGBWrite = oldSrgb; RenderTexture.ReleaseTemporary(buffer); Object.DestroyImmediate(readback); }
            }
            for (int y = 1; y < texture.height; ++y)
                for (int x = 0; x < texture.width; ++x)
                    if (MaxDifference(values[x], values[y * texture.width + x]) > .0001f) return null;
            var result = new LwguiGradient();
            for (int c = 0; c < 4; ++c)
            {
                // Retain every non-collinear texel, but do not turn a constant or exactly
                // linear LUT into hundreds of redundant editing handles. Double products
                // compare the original float samples without an approximation threshold.
                var indices = new List<int> { 0 };
                int anchor = 0;
                for (int x = 1; x < texture.width - 1; ++x)
                {
                    double left = (double)values[x][c] - values[anchor][c];
                    double right = (double)values[x + 1][c] - values[anchor][c];
                    if (left * (x + 1 - anchor) == right * (x - anchor)) continue;
                    indices.Add(x);
                    anchor = x;
                }
                indices.Add(texture.width - 1);
                var keys = indices.Select(x => new Keyframe(mode == ShadowRampSampling.Centers
                    ? (x + .5f) / texture.width : x / (float)(texture.width - 1), values[x][c])).ToArray();
                var curve = new AnimationCurve(keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever };
                for (int x = 0; x < keys.Length; ++x) { AnimationUtility.SetKeyLeftTangentMode(curve, x, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(curve, x, AnimationUtility.TangentMode.Linear); }
                result.rawCurves[c] = curve;
            }
            return result;
        }
        private static float MaxDifference(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r-b.r), Mathf.Abs(a.g-b.g), Mathf.Abs(a.b-b.b), Mathf.Abs(a.a-b.a));
        private static void ValidateFinite(LwguiGradient gradient, int width)
        {
            if (gradient == null) throw new ArgumentNullException(nameof(gradient));
            for (int i = 0; i <= width; ++i)
            {
                Color value = gradient.Evaluate(i / (float)width);
                for (int c = 0; c < 4; ++c)
                    if (float.IsNaN(value[c]) || float.IsInfinity(value[c]) || Mathf.Abs(value[c]) > 65504)
                        throw new ArgumentException("Shadow ramp values must fit finite RGBAHalf.");
            }
        }
        private static void RebuildAfterUndo()
        {
            foreach (var asset in Resources.FindObjectsOfTypeAll<LwguiShadowRampAsset>()) if (asset && AssetDatabase.Contains(asset)) asset.Bake();
            foreach (var source in Edited.Values.ToArray())
                if (source.Owner && !(source.Owner is LwguiShadowRampAsset))
                {
                    if (source is IShadowRampUndoSource undoSource) undoSource.RebuildAfterUndo();
                    else source.WriteGradient(Copy(source.ReadGradient()));
                }
            Previews.Clear();
            Display.Clear();
        }

        private sealed class NativeSource : IShadowRampSource, IShadowRampEncodingSource
        {
            private readonly LwguiShadowRampAsset asset;
            public NativeSource(LwguiShadowRampAsset value) { asset = value; }
            public Object Owner => asset;
            public Texture2D Texture => asset.LookupTexture;
            public bool Editable => CanWrite(asset);
            public ShadowRampResponseEncoding ResponseEncoding => asset.ResponseEncoding;
            public LwguiGradient ReadGradient() => asset.ReadGradient();
            public void WriteGradient(LwguiGradient value) => asset.SetGradient(value);
            public void Save() => asset.SaveGradient();
        }
    }
}
