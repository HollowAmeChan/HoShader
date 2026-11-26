using System;
using UnityEngine;

namespace LWGUI
{
    /// <summary>Public localization API for optional material inspector integrations.</summary>
    public static class Localization
    {
        public const string PreferenceKey = LocalizationCore.PreferenceKey;
        public const string CatalogRelativePath = LocalizationCore.CatalogRelativePath;
        public static bool English { get => LocalizationCore.English; set => LocalizationCore.English = value; }
        public static void ClearCache() => LocalizationCore.ClearCache();
        public readonly struct Scope : IDisposable
        {
            private readonly Shader previous;
            internal Scope(Shader next) { previous = LocalizationCore.SwapShader(next); }
            public void Dispose() => LocalizationCore.SwapShader(previous);
        }
        public static Scope Use(Shader shader) => new(shader);
        public static string Translate(string source, Shader shader = null) => LocalizationCore.Translate(source, shader);
        public static string TranslateForLanguage(string source, bool english, Shader shader = null) => LocalizationCore.TranslateForLanguage(source, english, shader);
        public static string SearchText(string source, Shader shader = null) => LocalizationCore.SearchText(source, shader);
        public static GUIContent Content(string source) => LocalizationCore.Content(source);
        public static GUIContent Content(string source, string tooltip) => LocalizationCore.Content(source, tooltip);
        public static GUIContent Content(GUIContent source) => LocalizationCore.Content(source);
        public static GUIContent[] Contents(GUIContent[] sources, bool options = false) => LocalizationCore.Contents(sources, options);
        public static void DrawLanguageToolbar(ref Rect available) => LocalizationCore.DrawLanguageToolbar(ref available);
        public static void DrawLanguageButtons(Rect rect) => LocalizationCore.DrawLanguageButtons(rect);
    }
}
