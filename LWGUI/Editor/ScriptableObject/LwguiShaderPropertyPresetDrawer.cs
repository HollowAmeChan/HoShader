// Copyright (c) Jason Ma
using UnityEngine;
using UnityEditor;

namespace LWGUI
{
	[CustomPropertyDrawer(typeof(LwguiShaderPropertyPreset.PropertyValue))]
	public class PropertyValueDrawer : PropertyDrawer
	{
		public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
		{
			EditorGUI.BeginProperty(position, label, property);

			var propertyNameProp = property.FindPropertyRelative("propertyName");
			var propertyTypeProp = property.FindPropertyRelative("propertyType");
			var floatValueProp = property.FindPropertyRelative("floatValue");
			var intValueProp = property.FindPropertyRelative("intValue");
			var colorValueProp = property.FindPropertyRelative("colorValue");
			var vectorValueProp = property.FindPropertyRelative("vectorValue");
			var textureValueProp = property.FindPropertyRelative("textureValue");

			float y = position.y;
			float lineHeight = EditorGUIUtility.singleLineHeight;
			float spacing = EditorGUIUtility.standardVerticalSpacing;

			Rect labelRect = new Rect(position.x, y, position.width, lineHeight);
			EditorGUI.LabelField(labelRect, label, EditorStyles.boldLabel);
			y += lineHeight + spacing;

			EditorGUI.indentLevel++;

			Rect propertyNameRect = new Rect(position.x, y, position.width, lineHeight);
			EditorGUI.PropertyField(propertyNameRect, propertyNameProp, Localization.Content("Property Name"));
			y += lineHeight + spacing;

			Rect propertyTypeRect = new Rect(position.x, y, position.width, lineHeight);
			EditorGUI.PropertyField(propertyTypeRect, propertyTypeProp, Localization.Content("Property Type"));
			y += lineHeight + spacing;

			var propertyType = (LwguiShaderPropertyPreset.PropertyType)propertyTypeProp.enumValueIndex;

			switch (propertyType)
			{
				case LwguiShaderPropertyPreset.PropertyType.Color:
					Rect colorRect = new Rect(position.x, y, position.width, lineHeight);
					EditorGUI.PropertyField(colorRect, colorValueProp, Localization.Content("Color Value"));
					break;

				case LwguiShaderPropertyPreset.PropertyType.Vector:
				Rect vectorRect = new Rect(position.x, y, position.width, lineHeight);
				vectorValueProp.vector4Value = EditorGUI.Vector4Field(vectorRect, Localization.Translate("Vector Value"), vectorValueProp.vector4Value);
				break;

				case LwguiShaderPropertyPreset.PropertyType.Float:
				case LwguiShaderPropertyPreset.PropertyType.Range:
					Rect floatRect = new Rect(position.x, y, position.width, lineHeight);
					EditorGUI.PropertyField(floatRect, floatValueProp, Localization.Content("Float Value"));
					break;

				case LwguiShaderPropertyPreset.PropertyType.Integer:
					Rect intRect = new Rect(position.x, y, position.width, lineHeight);
					EditorGUI.PropertyField(intRect, intValueProp, Localization.Content("Int Value"));
					break;

				case LwguiShaderPropertyPreset.PropertyType.Texture:
					Rect textureRect = new Rect(position.x, y, position.width, lineHeight);
					EditorGUI.PropertyField(textureRect, textureValueProp, Localization.Content("Texture Value"));
                    y += lineHeight + spacing;
                    var hasSt = property.FindPropertyRelative("hasTextureScaleAndOffset");
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, lineHeight), hasSt, Localization.Content("Include Texture ST"));
                    if (hasSt.boolValue)
                    {
                        y += lineHeight + spacing;
                        var st = property.FindPropertyRelative("textureScaleAndOffset");
                        Vector4 value = st.vector4Value;
                        Vector2 scale = EditorGUI.Vector2Field(new Rect(position.x, y, position.width, lineHeight), Localization.Content("Tiling"), new Vector2(value.x, value.y));
                        y += lineHeight + spacing;
                        Vector2 offset = EditorGUI.Vector2Field(new Rect(position.x, y, position.width, lineHeight), Localization.Content("Offset"), new Vector2(value.z, value.w));
                        st.vector4Value = new Vector4(scale.x, scale.y, offset.x, offset.y);
                    }
					break;
			}

			EditorGUI.indentLevel--;

			EditorGUI.EndProperty();
		}

		public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
		{
			float lineHeight = EditorGUIUtility.singleLineHeight;
			float spacing = EditorGUIUtility.standardVerticalSpacing;

			int lines = 4;
            if ((LwguiShaderPropertyPreset.PropertyType)property.FindPropertyRelative("propertyType").enumValueIndex == LwguiShaderPropertyPreset.PropertyType.Texture)
                lines += property.FindPropertyRelative("hasTextureScaleAndOffset").boolValue ? 3 : 1;
			return lines * lineHeight + (lines - 1) * spacing;
		}
	}
}
