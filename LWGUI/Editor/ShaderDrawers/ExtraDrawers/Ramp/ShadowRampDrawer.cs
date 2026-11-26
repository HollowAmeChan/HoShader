using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LWGUI.Runtime.LwguiGradient;
using LWGUI.LwguiGradientEditor;

namespace LWGUI
{
    // Same LWGUI ramp editor, with native HDR authoring and read-only legacy texture inputs.
    [LwguiDrawerCategory("Ramp", -9)]
    public class ShadowRampDrawer : RampDrawer
    {
        private readonly ShadowRampSampling sampling;
        private readonly string library;
        private readonly LwguiGradient.ChannelMask nativeChannels;
        public ShadowRampDrawer(string group) : this(group, "RGBA", "Endpoints", "") { }
        public ShadowRampDrawer(string group, string channels) : this(group, channels, "Endpoints", "") { }
        public ShadowRampDrawer(string group, string channels, string mode) : this(group, channels, mode, "") { }
        public ShadowRampDrawer(string group, string channels, string mode, string libraryKey) : base(group)
        {
            if (!Enum.TryParse(mode, true, out sampling)) throw new ArgumentException("ShadowRamp sampling must be Centers or Endpoints.");
            library = libraryKey;
            colorSpace = ColorSpace.Linear;
            viewChannelMask = channels.ToUpperInvariant() switch
            {
                "R" => LwguiGradient.ChannelMask.Red,
                "RGB" => LwguiGradient.ChannelMask.RGB,
                "RGBA" => LwguiGradient.ChannelMask.All,
                _ => throw new ArgumentException("ShadowRamp channels must be R, RGB or RGBA.")
            };
            nativeChannels = viewChannelMask;
        }
        protected override bool RequiresGradientMetadata => false;
        protected override bool CanEditGradient(MaterialProperty prop) => !prop.hasMixedValue
            && (!prop.textureValue || ShadowRampStorage.ReadForDisplay(prop.textureValue as Texture2D, sampling) != null);
        protected override bool CanPersistGradient(MaterialProperty prop) => !prop.hasMixedValue
            && ShadowRampStorage.CanEdit(prop.textureValue as Texture2D);
        protected override GUIContent GetEditButtonContent(MaterialProperty prop) => new GUIContent(
            EditorGUIUtility.IconContent("editicon.sml").image,
            prop.textureValue && !CanPersistGradient(prop) ? "Edit a Copy" : "Edit");
        protected override bool PrepareRampEdit(MaterialProperty prop, MaterialEditor editor)
        {
            if (CanPersistGradient(prop)) return true;
            var previous = prop.textureValue;
            CloneRampMap(prop, editor, ShadowRampStorage.Read(previous as Texture2D, sampling));
            return prop.textureValue != previous && CanPersistGradient(prop);
        }
        public override void DrawProp(Rect position, MaterialProperty prop, GUIContent label, MaterialEditor editor)
        {
            var content = new GUIContent(label);
            if (!prop.hasMixedValue && ShadowRampStorage.GetEncoding(prop.textureValue as Texture2D) == ShadowRampResponseEncoding.Weights)
            {
                content.text += " (" + Localization.Translate("Legacy Weights") + ")";
                content.tooltip += "\n" + Localization.Translate("Legacy response weights: RGB control imported shadow transitions, A controls the border response. Shadow colours remain separate material inputs.");
            }
            if (prop.textureValue && !prop.hasMixedValue && !CanPersistGradient(prop))
                content.tooltip += "\n" + Localization.Translate("Editing creates a writable copy in Assets and assigns it to this material. The source preset or texture stays unchanged.");
            base.DrawProp(position, prop, content, editor);
        }
        protected override LwguiGradient GetLwguiGradient(MaterialProperty prop, out bool isDirty)
        {
            viewChannelMask = ShadowRampStorage.GetEncoding(prop.textureValue as Texture2D) == ShadowRampResponseEncoding.Weights
                ? LwguiGradient.ChannelMask.All : nativeChannels;
            isDirty = !prop.hasMixedValue && ShadowRampStorage.IsDirty(prop.textureValue as Texture2D);
            return prop.hasMixedValue ? null : ShadowRampStorage.ReadForDisplay(prop.textureValue as Texture2D, sampling);
        }
        protected override void ChangeRampMap(MaterialProperty prop, LwguiGradient gradient) => ShadowRampStorage.Apply(prop.textureValue as Texture2D, gradient);
        protected override void SaveRampMap(MaterialProperty prop, LwguiGradient gradient) => ShadowRampStorage.Save(prop.textureValue as Texture2D);
        protected override LwguiGradient DiscardRampMap(MaterialProperty prop, LwguiGradient gradient)
        {
            var texture = prop.textureValue as Texture2D;
            ShadowRampStorage.Discard(texture);
            return ShadowRampStorage.Read(texture, sampling);
        }
        protected override void CloneRampMap(MaterialProperty prop, MaterialEditor editor, LwguiGradient gradient)
        {
            var source = prop.textureValue as Texture2D;
            if (!source || gradient == null) return;
            string path = PickPath(source.name + " Ramp", prop);
            if (string.IsNullOrEmpty(path)) return;
            var clone = ShadowRampStorage.Clone(source, path, sampling);
            Undo.RecordObjects(prop.targets, "Use Editable Shadow Ramp");
            SwitchRampMap(prop, clone.LookupTexture, 0);
            EditorGUIUtility.PingObject(clone);
        }
        protected override void CreateNewRampMap(MaterialProperty prop, MaterialEditor editor)
        {
            string path = PickPath(string.IsNullOrEmpty(library) ? "Shadow Ramp" : library + " Shadow Ramp", prop);
            if (string.IsNullOrEmpty(path)) return;
            var asset = ShadowRampStorage.Create(path, new LwguiGradient(), defaultWidth, sampling);
            SwitchRampMap(prop, asset.LookupTexture, 0);
            EditorGUIUtility.PingObject(asset);
        }
        private static string AssetFolder(UnityEngine.Object value)
        {
            string path = AssetDatabase.GetAssetPath(value);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal)) return null;
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            return AssetDatabase.IsValidFolder(folder) ? folder : null;
        }
        protected virtual string PickPath(string name, MaterialProperty prop)
        {
            var folder = AssetFolder(prop.textureValue)
                ?? ShadowRampStorage.LibraryRoots(library).FirstOrDefault(p => p.StartsWith("Assets/", StringComparison.Ordinal))
                ?? prop.targets.Select(AssetFolder).FirstOrDefault(p => p != null) ?? "Assets";
            return EditorUtility.SaveFilePanelInProject(Localization.Translate("Create Shadow Ramp"), name, "asset", Localization.Translate("Save an editable linear HDR ramp asset."), folder);
        }
        protected override void SwitchRampMap(MaterialProperty prop, Texture2D next, int index)
        {
            if (ShadowRampStorage.TryGetSource(prop.textureValue as Texture2D, out var current) && current is IShadowRampAssignmentSource assignment)
            {
                if (assignment.Assign(prop, next)) LWGUI.OnValidate(metaDatas);
                return;
            }
            base.SwitchRampMap(prop, next, index);
        }
        protected override void DrawRampObjectField(Rect rect, MaterialProperty prop, LwguiGradient gradient)
        {
            UnityEngine.Object current = prop.textureValue;
            if (ShadowRampStorage.TryGetSource(prop.textureValue as Texture2D, out var source) && source.Owner is ScriptableObject) current = source.Owner;
            EditorGUI.BeginChangeCheck();
            var selected = EditorGUI.ObjectField(rect, current, typeof(UnityEngine.Object), false);
            if (!Helper.EndChangeCheck(metaDatas, prop)) return;
            var texture = ShadowRampStorage.ResolveTexture(selected);
            if (selected && !texture) return;
            SwitchRampMap(prop, texture, 0);
        }
        protected override void DrawPreviewTextureOverride(Rect preview, Rect field, MaterialProperty prop, LwguiGradient gradient)
        {
            if (prop.hasMixedValue) return;
            if (gradient != null) base.DrawPreviewTextureOverride(preview, field, prop, gradient);
            else if (prop.textureValue) EditorGUI.DrawPreviewTexture(preview, prop.textureValue, null, ScaleMode.StretchToFill);
        }
        protected override void DrawRampSelector(Rect rect, MaterialProperty prop, LwguiGradient gradient)
        {
            if (Event.current.type != EventType.MouseDown || !rect.Contains(Event.current.mousePosition)) return;
            Event.current.Use();
            var roots = ShadowRampStorage.LibraryRoots(library).Concat(new[] { AssetFolder(prop.textureValue) })
                .Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
            var candidates = ShadowRampStorage.FindTextures(roots, sampling).ToList();
            if (prop.textureValue is Texture2D current && !candidates.Contains(current)) candidates.Insert(0, current);
            RampSelectorWindow.ShowWindow(prop, candidates.Distinct().ToArray(), SwitchRampMap);
        }
    }
}
