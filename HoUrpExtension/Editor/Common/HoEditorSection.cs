using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace HoUrpExtension.Editor
{
    internal static class HoEditorSection
    {
        public static string BoolSummary(SerializedProperty property)
        {
            return property != null && property.boolValue ? "开" : "关";
        }

        public static string BoolSummary(SerializedDataParameter parameter)
        {
            return BoolSummary(parameter?.value);
        }

        public static string EnumName(SerializedProperty property)
        {
            if (property == null || property.propertyType != SerializedPropertyType.Enum)
            {
                return "-";
            }

            int index = Mathf.Clamp(property.enumValueIndex, 0, property.enumDisplayNames.Length - 1);
            return property.enumDisplayNames[index];
        }

        public static string IntSummary(SerializedProperty property, string suffix = "")
        {
            return property != null ? property.intValue + suffix : "-";
        }

        public static string IntSummary(SerializedDataParameter parameter, string suffix = "")
        {
            return IntSummary(parameter?.value, suffix);
        }

        public static string EnumSummary(SerializedDataParameter parameter)
        {
            return EnumName(parameter?.value);
        }

        public static string FormatAvailable(bool available)
        {
            return available ? "可用" : "缺失";
        }
    }
}
