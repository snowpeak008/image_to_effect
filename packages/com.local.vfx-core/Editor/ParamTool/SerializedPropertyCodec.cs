using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.ParamTool
{
    /// <summary>
    /// Generic bidirectional SerializedObject / SerializedProperty codec for Unity 6.
    /// Captures full ParticleSystem modules (including CustomDataModule, MinMaxCurves,
    /// AnimationCurves, Gradients, enums, arrays, and references) without dropping unknown fields.
    /// </summary>
    public static class SerializedPropertyCodec
    {
        private static readonly HashSet<string> DefaultSkippedRootProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_ObjectHideFlags",
            "m_CorrespondingSourceObject",
            "m_PrefabInstance",
            "m_PrefabAsset",
            "m_GameObject",
            "m_Script",
            "m_EditorHideFlags",
            "m_EditorClassIdentifier"
        };

        public static JsonValue ExportObject(
            UnityEngine.Object target,
            HierarchyPathMap hierarchyMap,
            string nodePath,
            string componentName,
            List<UnsupportedFieldRecord> unsupported,
            HashSet<string> extraSkipRoots = null)
        {
            var rootObj = JsonValue.CreateObject();
            if (target == null) return rootObj;

            using var so = new SerializedObject(target);
            SerializedProperty it = so.GetIterator();
            bool enterChildren = true;
            while (it.Next(enterChildren))
            {
                enterChildren = false;
                if (it.depth != 0) continue;

                string propName = it.name;
                if (DefaultSkippedRootProperties.Contains(propName)) continue;
                if (extraSkipRoots != null && extraSkipRoots.Contains(propName)) continue;

                JsonValue encoded = EncodeProperty(it, hierarchyMap, nodePath, componentName, unsupported);
                if (encoded != null)
                {
                    rootObj[propName] = encoded;
                }
            }

            return rootObj;
        }

        public static void ImportObject(
            UnityEngine.Object target,
            JsonValue data,
            HierarchyPathMap hierarchyMap,
            HashSet<string> extraSkipRoots = null)
        {
            if (target == null || data == null || data.Kind != JsonValueKind.Object)
            {
                return;
            }

            using var so = new SerializedObject(target);
            foreach (var kv in data.ObjectItems)
            {
                string propName = kv.Key;
                if (DefaultSkippedRootProperties.Contains(propName)) continue;
                if (extraSkipRoots != null && extraSkipRoots.Contains(propName)) continue;

                SerializedProperty prop = so.FindProperty(propName);
                if (prop == null) continue;

                DecodeProperty(prop, kv.Value, hierarchyMap);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static JsonValue EncodeProperty(
            SerializedProperty prop,
            HierarchyPathMap hierarchyMap,
            string nodePath,
            string componentName,
            List<UnsupportedFieldRecord> unsupported)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return EncodeInteger(prop);

                case SerializedPropertyType.Boolean:
                    return JsonValue.FromBool(prop.boolValue);

                case SerializedPropertyType.Float:
                    if (string.Equals(prop.type, "double", StringComparison.Ordinal))
                    {
                        return JsonValue.FromDouble(prop.doubleValue);
                    }
                    return JsonValue.FromFloat(prop.floatValue);

                case SerializedPropertyType.String:
                    return JsonValue.FromString(prop.stringValue ?? string.Empty);

                case SerializedPropertyType.Color:
                    return VfxRecipeSchema.EncodeColor(prop.colorValue);

                case SerializedPropertyType.LayerMask:
                    return JsonValue.FromInt(prop.intValue);

                case SerializedPropertyType.Enum:
                {
                    var obj = JsonValue.CreateObject();
                    obj["value"] = JsonValue.FromInt(prop.intValue);
                    string[] names = prop.enumNames;
                    int idx = prop.enumValueIndex;
                    if (names != null && idx >= 0 && idx < names.Length)
                    {
                        obj["name"] = JsonValue.FromString(names[idx]);
                    }
                    return obj;
                }

                case SerializedPropertyType.Vector2:
                    return VfxRecipeSchema.EncodeVector2(prop.vector2Value);

                case SerializedPropertyType.Vector3:
                    return VfxRecipeSchema.EncodeVector3(prop.vector3Value);

                case SerializedPropertyType.Vector4:
                    return VfxRecipeSchema.EncodeVector4(prop.vector4Value);

                case SerializedPropertyType.Quaternion:
                    return VfxRecipeSchema.EncodeQuaternion(prop.quaternionValue);

                case SerializedPropertyType.Rect:
                {
                    Rect r = prop.rectValue;
                    var a = JsonValue.CreateArray();
                    a.Add(JsonValue.FromFloat(r.x));
                    a.Add(JsonValue.FromFloat(r.y));
                    a.Add(JsonValue.FromFloat(r.width));
                    a.Add(JsonValue.FromFloat(r.height));
                    return a;
                }

                case SerializedPropertyType.Bounds:
                {
                    Bounds b = prop.boundsValue;
                    var o = JsonValue.CreateObject();
                    o["center"] = VfxRecipeSchema.EncodeVector3(b.center);
                    o["size"] = VfxRecipeSchema.EncodeVector3(b.size);
                    return o;
                }

                case SerializedPropertyType.Vector2Int:
                {
                    Vector2Int v = prop.vector2IntValue;
                    var a = JsonValue.CreateArray();
                    a.Add(JsonValue.FromInt(v.x));
                    a.Add(JsonValue.FromInt(v.y));
                    return a;
                }

                case SerializedPropertyType.Vector3Int:
                {
                    Vector3Int v = prop.vector3IntValue;
                    var a = JsonValue.CreateArray();
                    a.Add(JsonValue.FromInt(v.x));
                    a.Add(JsonValue.FromInt(v.y));
                    a.Add(JsonValue.FromInt(v.z));
                    return a;
                }

                case SerializedPropertyType.RectInt:
                {
                    RectInt r = prop.rectIntValue;
                    var a = JsonValue.CreateArray();
                    a.Add(JsonValue.FromInt(r.x));
                    a.Add(JsonValue.FromInt(r.y));
                    a.Add(JsonValue.FromInt(r.width));
                    a.Add(JsonValue.FromInt(r.height));
                    return a;
                }

                case SerializedPropertyType.BoundsInt:
                {
                    BoundsInt b = prop.boundsIntValue;
                    var o = JsonValue.CreateObject();
                    o["position"] = EncodeInt3(b.position);
                    o["size"] = EncodeInt3(b.size);
                    return o;
                }

                case SerializedPropertyType.Character:
                    return JsonValue.FromInt(prop.intValue);

                case SerializedPropertyType.AnimationCurve:
                    return VfxRecipeSchema.EncodeAnimationCurve(prop.animationCurveValue);

                case SerializedPropertyType.Gradient:
                    return VfxRecipeSchema.EncodeGradient(prop.gradientValue);

                case SerializedPropertyType.Hash128:
                    return JsonValue.FromString(prop.hash128Value.ToString());

                case SerializedPropertyType.ObjectReference:
                    return VfxRecipeSchema.EncodeObjectReference(
                        prop.objectReferenceValue,
                        hierarchyMap,
                        nodePath,
                        componentName,
                        prop.propertyPath,
                        unsupported);

                case SerializedPropertyType.ArraySize:
                    return JsonValue.FromInt(prop.intValue);

                case SerializedPropertyType.Generic:
                    if (prop.isArray)
                    {
                        var arr = JsonValue.CreateArray();
                        int count = prop.arraySize;
                        for (int i = 0; i < count; i++)
                        {
                            SerializedProperty elem = prop.GetArrayElementAtIndex(i);
                            arr.Add(EncodeProperty(elem, hierarchyMap, nodePath, componentName, unsupported) ?? JsonValue.Null);
                        }
                        return arr;
                    }
                    else
                    {
                        var obj = JsonValue.CreateObject();
                        SerializedProperty child = prop.Copy();
                        SerializedProperty end = prop.GetEndProperty();
                        int targetDepth = prop.depth + 1;

                        if (child.Next(true))
                        {
                            while (!SerializedProperty.EqualContents(child, end))
                            {
                                if (child.depth == targetDepth)
                                {
                                    JsonValue childVal = EncodeProperty(child, hierarchyMap, nodePath, componentName, unsupported);
                                    if (childVal != null)
                                    {
                                        obj[child.name] = childVal;
                                    }
                                }

                                if (!child.Next(false))
                                {
                                    break;
                                }
                            }
                        }
                        return obj;
                    }

                case SerializedPropertyType.ExposedReference:
                case SerializedPropertyType.ManagedReference:
                case SerializedPropertyType.FixedBufferSize:
                default:
                    unsupported?.Add(new UnsupportedFieldRecord
                    {
                        NodePath = nodePath,
                        Component = componentName,
                        PropertyPath = prop.propertyPath,
                        Reason = $"SerializedPropertyType '{prop.propertyType}' is not supported for deterministic round-trip.",
                        RawValue = prop.type
                    });
                    return null;
            }
        }

        private static void DecodeProperty(
            SerializedProperty prop,
            JsonValue val,
            HierarchyPathMap hierarchyMap)
        {
            if (prop == null || val == null) return;

            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer:
                    DecodeInteger(prop, val);
                    break;

                case SerializedPropertyType.Boolean:
                    if (val.Kind == JsonValueKind.Bool) prop.boolValue = val.BoolValue;
                    break;

                case SerializedPropertyType.Float:
                    if (string.Equals(prop.type, "double", StringComparison.Ordinal))
                    {
                        prop.doubleValue = val.AsDouble();
                    }
                    else
                    {
                        prop.floatValue = val.AsFloat();
                    }
                    break;

                case SerializedPropertyType.String:
                    if (val.Kind == JsonValueKind.String) prop.stringValue = val.StringValue;
                    break;

                case SerializedPropertyType.Color:
                    prop.colorValue = VfxRecipeSchema.DecodeColor(val, prop.colorValue);
                    break;

                case SerializedPropertyType.LayerMask:
                    prop.intValue = val.AsInt(prop.intValue);
                    break;

                case SerializedPropertyType.Enum:
                    if (val.Kind == JsonValueKind.Object)
                    {
                        string enumName = val["name"]?.AsString();
                        bool matchedByName = false;
                        if (!string.IsNullOrEmpty(enumName) && prop.enumNames != null)
                        {
                            for (int i = 0; i < prop.enumNames.Length; i++)
                            {
                                if (string.Equals(prop.enumNames[i], enumName, StringComparison.Ordinal))
                                {
                                    // Prefer numeric value when present and consistent, otherwise use matched index
                                    if (val.TryGetProperty("value", out JsonValue numVal))
                                    {
                                        prop.intValue = numVal.AsInt();
                                    }
                                    else
                                    {
                                        prop.enumValueIndex = i;
                                    }
                                    matchedByName = true;
                                    break;
                                }
                            }
                        }

                        if (!matchedByName && val.TryGetProperty("value", out JsonValue rawVal))
                        {
                            prop.intValue = rawVal.AsInt();
                        }
                    }
                    else if (val.Kind == JsonValueKind.Integer || val.Kind == JsonValueKind.Number)
                    {
                        prop.intValue = val.AsInt();
                    }
                    else if (val.Kind == JsonValueKind.String && prop.enumNames != null)
                    {
                        for (int i = 0; i < prop.enumNames.Length; i++)
                        {
                            if (string.Equals(prop.enumNames[i], val.StringValue, StringComparison.OrdinalIgnoreCase))
                            {
                                prop.enumValueIndex = i;
                                break;
                            }
                        }
                    }
                    break;

                case SerializedPropertyType.Vector2:
                    prop.vector2Value = VfxRecipeSchema.DecodeVector2(val, prop.vector2Value);
                    break;

                case SerializedPropertyType.Vector3:
                    prop.vector3Value = VfxRecipeSchema.DecodeVector3(val, prop.vector3Value);
                    break;

                case SerializedPropertyType.Vector4:
                    prop.vector4Value = VfxRecipeSchema.DecodeVector4(val, prop.vector4Value);
                    break;

                case SerializedPropertyType.Quaternion:
                    prop.quaternionValue = VfxRecipeSchema.DecodeQuaternion(val, prop.quaternionValue);
                    break;

                case SerializedPropertyType.Rect:
                    if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 4)
                    {
                        prop.rectValue = new Rect(val[0].AsFloat(), val[1].AsFloat(), val[2].AsFloat(), val[3].AsFloat());
                    }
                    break;

                case SerializedPropertyType.Bounds:
                    if (val.Kind == JsonValueKind.Object)
                    {
                        prop.boundsValue = new Bounds(
                            VfxRecipeSchema.DecodeVector3(val["center"]),
                            VfxRecipeSchema.DecodeVector3(val["size"]));
                    }
                    break;

                case SerializedPropertyType.Vector2Int:
                    if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 2)
                    {
                        prop.vector2IntValue = new Vector2Int(val[0].AsInt(), val[1].AsInt());
                    }
                    break;

                case SerializedPropertyType.Vector3Int:
                    if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 3)
                    {
                        prop.vector3IntValue = new Vector3Int(val[0].AsInt(), val[1].AsInt(), val[2].AsInt());
                    }
                    break;

                case SerializedPropertyType.RectInt:
                    if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 4)
                    {
                        prop.rectIntValue = new RectInt(val[0].AsInt(), val[1].AsInt(), val[2].AsInt(), val[3].AsInt());
                    }
                    break;

                case SerializedPropertyType.BoundsInt:
                    if (val.Kind == JsonValueKind.Object)
                    {
                        prop.boundsIntValue = new BoundsInt(
                            DecodeInt3(val["position"]),
                            DecodeInt3(val["size"]));
                    }
                    break;

                case SerializedPropertyType.Character:
                    prop.intValue = val.AsInt(prop.intValue);
                    break;

                case SerializedPropertyType.AnimationCurve:
                    if (val.Kind == JsonValueKind.Object)
                    {
                        prop.animationCurveValue = VfxRecipeSchema.DecodeAnimationCurve(val);
                    }
                    break;

                case SerializedPropertyType.Gradient:
                    if (val.Kind == JsonValueKind.Object)
                    {
                        prop.gradientValue = VfxRecipeSchema.DecodeGradient(val);
                    }
                    break;

                case SerializedPropertyType.Hash128:
                    if (val.Kind == JsonValueKind.String)
                    {
                        prop.hash128Value = Hash128.Parse(val.StringValue);
                    }
                    break;

                case SerializedPropertyType.ObjectReference:
                    if (VfxRecipeSchema.TryResolveObjectReference(val, hierarchyMap, null, out UnityEngine.Object resolved))
                    {
                        prop.objectReferenceValue = resolved;
                    }
                    break;

                case SerializedPropertyType.ArraySize:
                    prop.intValue = val.AsInt(prop.intValue);
                    break;

                case SerializedPropertyType.Generic:
                    if (prop.isArray && val.Kind == JsonValueKind.Array)
                    {
                        int count = val.ArrayItems.Count;
                        prop.arraySize = count;
                        for (int i = 0; i < count; i++)
                        {
                            SerializedProperty elem = prop.GetArrayElementAtIndex(i);
                            DecodeProperty(elem, val[i], hierarchyMap);
                        }
                    }
                    else if (!prop.isArray && val.Kind == JsonValueKind.Object)
                    {
                        foreach (var kv in val.ObjectItems)
                        {
                            SerializedProperty child = prop.FindPropertyRelative(kv.Key);
                            if (child != null)
                            {
                                DecodeProperty(child, kv.Value, hierarchyMap);
                            }
                        }
                    }
                    break;
            }
        }

        private static JsonValue EncodeInteger(SerializedProperty prop)
        {
            switch (prop.numericType)
            {
                case SerializedPropertyNumericType.UInt32:
                    return JsonValue.FromLong(prop.uintValue);
                case SerializedPropertyNumericType.Int64:
                    return JsonValue.FromLong(prop.longValue);
                case SerializedPropertyNumericType.UInt64:
                    return JsonValue.FromLong(unchecked((long)prop.ulongValue));
                default:
                    return JsonValue.FromLong(prop.longValue);
            }
        }

        private static void DecodeInteger(SerializedProperty prop, JsonValue val)
        {
            switch (prop.numericType)
            {
                case SerializedPropertyNumericType.UInt32:
                    prop.uintValue = unchecked((uint)val.AsLong());
                    break;
                case SerializedPropertyNumericType.Int64:
                    prop.longValue = val.AsLong();
                    break;
                case SerializedPropertyNumericType.UInt64:
                    prop.ulongValue = unchecked((ulong)val.AsLong());
                    break;
                default:
                    prop.longValue = val.AsLong();
                    break;
            }
        }

        private static JsonValue EncodeInt3(Vector3Int v)
        {
            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromInt(v.x));
            a.Add(JsonValue.FromInt(v.y));
            a.Add(JsonValue.FromInt(v.z));
            return a;
        }

        private static Vector3Int DecodeInt3(JsonValue j)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 3) return Vector3Int.zero;
            return new Vector3Int(j[0].AsInt(), j[1].AsInt(), j[2].AsInt());
        }
    }
}
