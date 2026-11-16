using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>
    /// Transfers source values through the current host's SerializedProperty
    /// types. EditorJsonUtility.FromJsonOverwrite cannot infer source struct
    /// versions from a TypeTree value dump and invokes destructive old-version
    /// migration (delay, bursts, scale mode and float gradients were affected).
    /// Unknown fork fields are reported; no source value is replaced by a default.
    /// </summary>
    public static class EndfieldNativeSerializedJson
    {
        public sealed class Result
        {
            public int assigned;
            public readonly List<string> absent = new List<string>();
            public readonly List<string> unsupported = new List<string>();
        }

        public static Result Apply(string source, Object target)
        {
            var input = new Parser(source).Read() as Dictionary<string, object>;
            if (input == null) throw new InvalidDataException("Require a source property object.");
            var result = new Result();
            var native = new SerializedObject(target);
            native.Update();
            foreach (var pair in input) Assign(native.FindProperty(pair.Key), pair.Value, pair.Key, result);
            native.ApplyModifiedPropertiesWithoutUndo();
            return result;
        }

        static void Assign(SerializedProperty property, object input, string path, Result result)
        {
            if (property == null) { result.absent.Add(path); return; }
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            {
                if (!(input is List<object> list)) { result.unsupported.Add(path + " [array expected]"); return; }
                property.arraySize = list.Count;
                for (int i = 0; i < list.Count; i++) Assign(property.GetArrayElementAtIndex(i), list[i], path + "[" + i + "]", result);
                result.assigned++;
                return;
            }
            var map = input as Dictionary<string, object>;
            switch (property.propertyType)
            {
                case SerializedPropertyType.Generic:
                    if (map == null) { result.unsupported.Add(path + " [object expected]"); return; }
                    bool disabled = map.TryGetValue("enabled", out var enabled) && !Bool(enabled);
                    foreach (var pair in map)
                    {
                        if (disabled && pair.Key != "enabled") continue;
                        Assign(property.FindPropertyRelative(pair.Key), pair.Value, path + "." + pair.Key, result);
                    }
                    return;
                case SerializedPropertyType.Integer:
                    property.longValue = Convert.ToInt64(input, CultureInfo.InvariantCulture); break;
                case SerializedPropertyType.LayerMask:
                    // TypeTree exports LayerMask as its exact m_Bits struct,
                    // whereas SerializedProperty exposes the 32-bit mask as a
                    // scalar. Preserve all bits (including source uint -1),
                    // without accepting arbitrary objects as integer values.
                    if (map != null)
                    {
                        if (map.Count != 1 || !map.TryGetValue("m_Bits", out input))
                            throw new InvalidDataException("Require exact LayerMask m_Bits at " + path);
                    }
                    long bits = Convert.ToInt64(input, CultureInfo.InvariantCulture);
                    if (bits < int.MinValue || bits > uint.MaxValue)
                        throw new InvalidDataException("LayerMask exceeds 32-bit source storage at " + path);
                    property.intValue = unchecked((int)bits); break;
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.ArraySize:
                    property.intValue = unchecked((int)Convert.ToInt64(input, CultureInfo.InvariantCulture)); break;
                case SerializedPropertyType.Boolean: property.boolValue = Bool(input); break;
                case SerializedPropertyType.Float: property.doubleValue = Number(input); break;
                case SerializedPropertyType.String: property.stringValue = input as string ?? ""; break;
                case SerializedPropertyType.Color: property.colorValue = ColorValue(map); break;
                case SerializedPropertyType.Vector2: property.vector2Value = new Vector2(F(map, "x"), F(map, "y")); break;
                case SerializedPropertyType.Vector3: property.vector3Value = new Vector3(F(map, "x"), F(map, "y"), F(map, "z")); break;
                case SerializedPropertyType.Vector4: property.vector4Value = new Vector4(F(map, "x"), F(map, "y"), F(map, "z"), F(map, "w")); break;
                case SerializedPropertyType.Quaternion: property.quaternionValue = new Quaternion(F(map, "x"), F(map, "y"), F(map, "z"), F(map, "w")); break;
                case SerializedPropertyType.ObjectReference:
                    if (map == null || map.Count != 1 || !map.ContainsKey("instanceID"))
                    { result.unsupported.Add(path + " [resolved instance pointer expected]"); return; }
                    int id = checked((int)Number(map["instanceID"]));
                    property.objectReferenceValue = id == 0 ? null : EditorUtility.InstanceIDToObject(id);
                    break;
                case SerializedPropertyType.AnimationCurve:
                    // All 8,000 original particle curves use this exact native
                    // infinity/rotation contract. Keep the fresh host curve's
                    // native default wrapping; do not cast internal enum 2 to
                    // public WrapMode (whose numeric enum is different).
                    if (map == null || F(map, "m_PreInfinity") != 2 || F(map, "m_PostInfinity") != 2 || F(map, "m_RotationOrder") != 4)
                    { result.unsupported.Add(path + " [unverified curve infinity/rotation]"); return; }
                    var curve = property.animationCurveValue ?? new AnimationCurve();
                    curve.keys = ((List<object>)map["m_Curve"]).Select(value =>
                    {
                        var key = (Dictionary<string, object>)value;
                        return new Keyframe(F(key, "time"), F(key, "value"), F(key, "inSlope"), F(key, "outSlope"),
                            F(key, "inWeight"), F(key, "outWeight")) { weightedMode = (WeightedMode)(int)F(key, "weightedMode") };
                    }).ToArray();
                    property.animationCurveValue = curve;
                    break;
                case SerializedPropertyType.Gradient:
                    if (map == null) { result.unsupported.Add(path + " [gradient expected]"); return; }
                    int colors = (int)F(map, "m_NumColorKeys"), alphas = (int)F(map, "m_NumAlphaKeys");
                    if (colors < 2 || colors > 8 || alphas < 2 || alphas > 8)
                    { result.unsupported.Add(path + " [gradient key count outside native contract]"); return; }
                    var gradient = property.gradientValue ?? new Gradient();
                    gradient.mode = (GradientMode)(int)F(map, "m_Mode");
                    var colorKeys = new GradientColorKey[colors];
                    var alphaKeys = new GradientAlphaKey[alphas];
                    for (int i = 0; i < colors; i++) colorKeys[i] = new GradientColorKey(ColorValue((Dictionary<string, object>)map["key" + i]), F(map, "ctime" + i) / 65535f);
                    for (int i = 0; i < alphas; i++) alphaKeys[i] = new GradientAlphaKey(F((Dictionary<string, object>)map["key" + i], "a"), F(map, "atime" + i) / 65535f);
                    gradient.SetKeys(colorKeys, alphaKeys);
                    property.gradientValue = gradient;
                    break;
                default:
                    result.unsupported.Add(path + " [" + property.propertyType + "]"); return;
            }
            result.assigned++;
        }

        static bool Bool(object value) => value is bool b ? b : Number(value) != 0;
        static double Number(object value)
        {
            if (value is string s)
            {
                if (s == "Infinity" || s == "+Infinity" || s == "∞" || s == ".inf") return double.PositiveInfinity;
                if (s == "-Infinity" || s == "-∞" || s == "-.inf") return double.NegativeInfinity;
            }
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }
        static float F(Dictionary<string, object> value, string name) => value != null && value.TryGetValue(name, out var v) ? (float)Number(v) : throw new InvalidDataException("Missing scalar " + name);
        static Color ColorValue(Dictionary<string, object> value) => new Color(F(value, "r"), F(value, "g"), F(value, "b"), F(value, "a"));

        // Small strict JSON reader keeps this local test helper independent of
        // optional JSON packages. Integers retain 64-bit precision.
        sealed class Parser
        {
            readonly string text;
            int at;
            public Parser(string text) { this.text = text; }
            public object Read() { object value = Value(); White(); if (at != text.Length) Fail(); return value; }
            void White() { while (at < text.Length && char.IsWhiteSpace(text[at])) at++; }
            void Fail() { throw new InvalidDataException("Invalid source JSON at " + at); }
            bool Eat(char c) { White(); if (at < text.Length && text[at] == c) { at++; return true; } return false; }
            void Need(char c) { if (!Eat(c)) Fail(); }
            object Value()
            {
                White(); if (at >= text.Length) { Fail(); return null; }
                if (text[at] == '{')
                {
                    at++; var map = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Eat('}')) return map;
                    do { string key = String(); Need(':'); map.Add(key, Value()); } while (Eat(','));
                    Need('}'); return map;
                }
                if (text[at] == '[')
                {
                    at++; var list = new List<object>(); if (Eat(']')) return list;
                    do { list.Add(Value()); } while (Eat(',')); Need(']'); return list;
                }
                if (text[at] == '"') return String();
                foreach (var literal in new[] { "true", "false", "null" })
                    if (at + literal.Length <= text.Length && text.Substring(at, literal.Length) == literal)
                    { at += literal.Length; return literal == "null" ? null : (object)(literal == "true"); }
                int start = at;
                while (at < text.Length && "-+0123456789.eE".IndexOf(text[at]) >= 0) at++;
                if (start == at) { Fail(); return null; }
                string number = text.Substring(start, at - start);
                if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integer)) return integer;
                if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double floating)) return floating;
                Fail(); return null;
            }
            string String()
            {
                Need('"'); var value = new StringBuilder();
                while (at < text.Length)
                {
                    char c = text[at++]; if (c == '"') return value.ToString();
                    if (c != '\\') { value.Append(c); continue; }
                    if (at >= text.Length) { Fail(); return null; }
                    c = text[at++];
                    switch (c)
                    {
                        case '"': case '\\': case '/': value.Append(c); break;
                        case 'b': value.Append('\b'); break; case 'f': value.Append('\f'); break;
                        case 'n': value.Append('\n'); break; case 'r': value.Append('\r'); break; case 't': value.Append('\t'); break;
                        case 'u':
                            if (at + 4 > text.Length) { Fail(); return null; }
                            value.Append((char)ushort.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); at += 4; break;
                        default: Fail(); break;
                    }
                }
                Fail(); return null;
            }
        }
    }
}
