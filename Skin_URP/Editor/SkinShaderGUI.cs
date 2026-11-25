using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinStylizedURP.Editor
{
    public sealed class SkinShaderGUI : ShaderGUI
    {
        private const string RampAssetFolder = "Packages/com.hoshader.skin-urp-stylized/Runtime/Textures/";
        private const string RampProperty = "_RampMap";
        private const string UseRampProperty = "_UseRamp";
        private const string UseFaceProperty = "_UseFaceSdf";
        private const string FaceMapProperty = "_FaceSdfMap";
        private const string HoCastShadowsProperty = "_UseHoCastShadows";
        private const string TensionProperty = "_HoTesionEnabled";
        private const string TensionMapsProperty = "_HoTesionMaps";
        private const string SssProfileProperty = "_HoSSSProfileId";

        private static readonly Color SectionAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly GUIContent BaseMapLabel = new GUIContent("Base Map");
        private static readonly GUIContent NormalMapLabel = new GUIContent("Normal Map");
        private static readonly GUIContent OcclusionMapLabel = new GUIContent("AO Map", "Linear visibility in R.");
        private static readonly GUIContent RampLabel = new GUIContent(
            "Shadow Ramp", "Linear RGBA. RGB colors the transition and A controls direct light. An empty slot uses the analytic curve.");
        private static readonly GUIContent FaceMapLabel = new GUIContent(
            "Face SDF", "Linear RGBA. R and G provide the diffuse grade. B encodes the diffuse normal direction.");
        private static readonly GUIContent ThicknessLabel = new GUIContent("Thickness Map", "Linear weight in R for Ho SSS.");
        private static readonly GUIContent TensionBaseMapLabel = new GUIContent("Target Base Color");
        private static readonly GUIContent TensionNormalMapLabel = new GUIContent("Target Normal Map");

        private bool showHo;
        private bool showRendering;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            DrawSurface(editor, properties);
            DrawLighting(editor, properties);
            DrawFace(editor, properties);
            DrawHo(editor, properties);

            if (DrawFoldout(ref showRendering, "Rendering"))
            {
                DrawProperty(editor, properties, "_Cull");
                editor.EnableInstancingField();
            }

            if (EditorGUI.EndChangeCheck())
            {
                foreach (Material material in editor.targets)
                    SyncMaterial(material);
            }
        }

        public override void ValidateMaterial(Material material) => SyncMaterial(material);

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            SyncMaterial(material);
        }

        /// <summary>Refreshes derived shader flags after editor scripts change Skin material properties.</summary>
        public static void SyncMaterial(Material material)
        {
            if (material == null)
                return;

            if (material.HasProperty(UseRampProperty) && material.HasProperty(RampProperty))
            {
                float useRamp = HasTexture(material, RampProperty) ? 1f : 0f;
                if (material.GetFloat(UseRampProperty) != useRamp)
                    material.SetFloat(UseRampProperty, useRamp);
            }

            if (material.HasProperty(UseFaceProperty))
                SetLocalKeyword(material, "_SKIN_FACE_SDF", Enabled(material, UseFaceProperty) && HasTexture(material, FaceMapProperty));

            if (material.HasProperty(HoCastShadowsProperty))
                SetLocalKeyword(material, "_SKIN_HO_CAST_SHADOWS", Enabled(material, HoCastShadowsProperty));

            if (material.HasProperty(TensionProperty))
                SetLocalKeyword(material, "_HO_GD_TENSION", Enabled(material, TensionProperty));

            if (material.HasProperty(TensionMapsProperty))
            {
                var maps = new Vector4(
                    HasTexture(material, "_HoTesionStretchBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionBaseColor") ? 1f : 0f,
                    HasTexture(material, "_HoTesionStretchNormal") ? 1f : 0f,
                    HasTexture(material, "_HoTesionCompressionNormal") ? 1f : 0f);
                if (material.GetVector(TensionMapsProperty) != maps)
                    material.SetVector(TensionMapsProperty, maps);
            }
        }

        private void DrawSurface(MaterialEditor editor, MaterialProperty[] properties)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("Surface");
                MaterialProperty baseMap = FindProperty("_BaseMap", properties);
                editor.TexturePropertySingleLine(BaseMapLabel, baseMap, FindProperty("_BaseColor", properties));
                editor.TextureScaleOffsetProperty(baseMap);
                editor.TexturePropertySingleLine(NormalMapLabel, FindProperty("_BumpMap", properties),
                    FindProperty("_BumpScale", properties));

                MaterialProperty source = FindProperty("_OcclusionSource", properties);
                editor.ShaderProperty(source, source.displayName);
                if (source.hasMixedValue || source.floatValue < 0.5f)
                {
                    MaterialProperty occlusion = FindProperty("_OcclusionMap", properties);
                    editor.TexturePropertySingleLine(OcclusionMapLabel, occlusion);
                    if (HasSrgbTexture(occlusion))
                        EditorGUILayout.HelpBox("AO Map uses linear data. Disable sRGB on the texture.", MessageType.Warning);
                }
                DrawProperty(editor, properties, "_OcclusionStrength");
            }
        }

        private void DrawLighting(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("Lighting");
                MaterialProperty ramp = FindProperty(RampProperty, properties);
                editor.TexturePropertySingleLine(RampLabel, ramp);
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawRampButton(editor, ramp, "Neutral", "ShadowNeutral.png", EditorStyles.miniButtonLeft);
                    DrawRampButton(editor, ramp, "Warm", "ShadowWarm.png", EditorStyles.miniButtonRight);
                }

                if (HasSrgbTexture(ramp))
                    EditorGUILayout.HelpBox("Shadow Ramp uses linear RGBA data. Disable sRGB and retain input alpha.", MessageType.Warning);

                DrawProperty(editor, properties, "_ShadowTint");
                DrawProperty(editor, properties, "_ReceiveShadows");
                DrawProperty(editor, properties, "_MainLightStrength");
                DrawProperty(editor, properties, "_IndirectStrength");
                EditorGUILayout.Space(3f);
                DrawProperty(editor, properties, "_Smoothness");
                DrawProperty(editor, properties, "_SpecularStrength");
            }
        }

        private void DrawFace(MaterialEditor editor, MaterialProperty[] properties)
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawSectionHeader("Face");
                MaterialProperty useFace = FindProperty(UseFaceProperty, properties);
                editor.ShaderProperty(useFace, useFace.displayName);
                if (!IsOnOrMixed(useFace))
                    return;

                MaterialProperty faceMap = FindProperty(FaceMapProperty, properties);
                editor.TexturePropertySingleLine(FaceMapLabel, faceMap);
                DrawProperty(editor, properties, "_FaceGeometryBlend");

                if (HasSrgbTexture(faceMap))
                    EditorGUILayout.HelpBox("Face SDF uses linear RGBA data. Disable sRGB on the texture.", MessageType.Warning);
                if (HasEnabledFaceWithoutMap(faceMap))
                    EditorGUILayout.HelpBox("Face SDF uses geometry lighting until an SDF texture is assigned.", MessageType.Info);
            }
        }

        private void DrawHo(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty tension = FindProperty(TensionProperty, properties, false);
            MaterialProperty profile = FindProperty(SssProfileProperty, properties, false);
            MaterialProperty semanticWeight = FindProperty("_HoSemanticWeight", properties, false);
            MaterialProperty castShadows = FindProperty(HoCastShadowsProperty, properties, false);
            if ((tension == null && profile == null && semanticWeight == null && castShadows == null)
                || !DrawFoldout(ref showHo, "Ho Integration"))
                return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (castShadows != null)
                    editor.ShaderProperty(castShadows, castShadows.displayName);

                if (tension != null)
                {
                    EditorGUILayout.LabelField("GeometryData Tension", EditorStyles.boldLabel);
                    editor.ShaderProperty(tension, tension.displayName);
                    if (IsOnOrMixed(tension))
                    {
                        DrawProperty(editor, properties, "_HoTesionStrength");
                        DrawTensionTarget(editor, properties, "Stretch", "_HoTesionStretch");
                        DrawTensionTarget(editor, properties, "Compression", "_HoTesionCompression");
                    }
                }

                if (profile != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Subsurface Scattering", EditorStyles.boldLabel);
                    editor.ShaderProperty(profile, profile.displayName);
                    DrawProperty(editor, properties, "_HoSurfaceThickness");
                    MaterialProperty map = FindProperty("_SSSThicknessMap", properties, false);
                    if (map != null)
                    {
                        MaterialProperty scale = FindProperty("_HoSSSThicknessScale", properties, false);
                        editor.TexturePropertySingleLine(ThicknessLabel, map, scale);
                        if (HasSrgbTexture(map))
                            EditorGUILayout.HelpBox("Thickness Map uses linear data. Disable sRGB on the texture.", MessageType.Warning);
                    }
                }

                if (semanticWeight != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Surface Semantics", EditorStyles.boldLabel);
                    editor.ShaderProperty(semanticWeight, semanticWeight.displayName);
                    MaterialProperty mask = FindProperty("_HoSemanticMask", properties, false);
                    if (mask != null)
                        editor.TexturePropertySingleLine(new GUIContent(mask.displayName), mask);
                    DrawProperty(editor, properties, "_HoSurfaceMaterialClassId");
                }
            }
        }

        private void DrawTensionTarget(MaterialEditor editor, MaterialProperty[] properties, string label, string prefix)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            MaterialProperty colorMap = FindProperty(prefix + "BaseColor", properties, false);
            MaterialProperty normalMap = FindProperty(prefix + "Normal", properties, false);
            if (colorMap != null)
                editor.TexturePropertySingleLine(TensionBaseMapLabel, colorMap, FindProperty(prefix + "Color", properties, false));
            if (normalMap != null)
                editor.TexturePropertySingleLine(TensionNormalMapLabel, normalMap, FindProperty(prefix + "NormalScale", properties, false));
            if (colorMap != null && (HasTexture(colorMap) || (normalMap != null && HasTexture(normalMap))))
                editor.TextureScaleOffsetProperty(colorMap);
            DrawProperty(editor, properties, prefix + "Range");
            DrawProperty(editor, properties, prefix + "Strength");
        }

        private void DrawProperty(MaterialEditor editor, MaterialProperty[] properties, string name)
        {
            MaterialProperty property = FindProperty(name, properties, false);
            if (property != null)
                editor.ShaderProperty(property, property.displayName);
        }

        private static void DrawRampButton(MaterialEditor editor, MaterialProperty ramp, string label, string fileName, GUIStyle style)
        {
            if (!GUILayout.Button(label, style))
                return;

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(RampAssetFolder + fileName);
            if (texture == null)
                return;

            editor.RegisterPropertyChangeUndo("Apply " + label + " Shadow Ramp");
            ramp.textureValue = texture;
            foreach (Material material in editor.targets)
                SyncMaterial(material);
        }

        private static bool HasTexture(Material material, string property) =>
            material.HasProperty(property) && material.GetTexture(property) != null;

        private static bool HasTexture(MaterialProperty property) => property.hasMixedValue || property.textureValue != null;

        private static bool Enabled(Material material, string property) => material.GetFloat(property) > 0.5f;

        private static bool IsOnOrMixed(MaterialProperty property) => property.hasMixedValue || property.floatValue > 0.5f;

        private static bool HasEnabledFaceWithoutMap(MaterialProperty property)
        {
            foreach (Material material in property.targets)
            {
                if (Enabled(material, UseFaceProperty) && !HasTexture(material, FaceMapProperty))
                    return true;
            }
            return false;
        }

        private static bool HasSrgbTexture(MaterialProperty property)
        {
            foreach (Material material in property.targets)
            {
                Texture texture = material.GetTexture(property.name);
                if (texture == null)
                    continue;

                string path = AssetDatabase.GetAssetPath(texture);
                if (!string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is TextureImporter importer && importer.sRGBTexture)
                    return true;
            }
            return false;
        }

        private static void SetLocalKeyword(Material material, string name, bool enabled)
        {
            LocalKeyword keyword = material.shader.keywordSpace.FindKeyword(name);
            if (keyword.isValid && material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(keyword, enabled);
        }

        private static void DrawSectionHeader(string label)
        {
            Rect header = EditorGUILayout.GetControlRect(false, 24f);
            Color background = EditorGUIUtility.isProSkin ? new Color(0.17f, 0.18f, 0.20f) : new Color(0.82f, 0.83f, 0.85f);
            EditorGUI.DrawRect(header, background);
            EditorGUI.DrawRect(new Rect(header.x, header.y, 4f, header.height), SectionAccent);
            header.xMin += 12f;
            EditorGUI.LabelField(header, label, EditorStyles.boldLabel);
            EditorGUILayout.Space(3f);
        }

        private static bool DrawFoldout(ref bool open, string label)
        {
            EditorGUILayout.Space();
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, label);
            EditorGUILayout.EndFoldoutHeaderGroup();
            return open;
        }
    }
}
