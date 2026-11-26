using UnityEditor;
using UnityEngine;

namespace HoShader.EnvironmentURP.Editor
{
    public sealed class EnvironmentSkyShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            foreach (MaterialProperty property in properties)
                if ((property.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HideInInspector) == 0 && !property.name.StartsWith("_GUI_", System.StringComparison.Ordinal))
                    editor.DefaultShaderProperty(property, property.displayName);
            editor.RenderQueueField();
            editor.EnableInstancingField();
            editor.LightmapEmissionProperty();
            editor.DoubleSidedGIField();
        }
    }
}
