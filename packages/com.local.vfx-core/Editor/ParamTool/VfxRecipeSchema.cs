using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.ParamTool
{
    public sealed class UnsupportedFieldRecord
    {
        public string NodePath { get; set; }
        public string Component { get; set; }
        public string PropertyPath { get; set; }
        public string Reason { get; set; }
        public string RawValue { get; set; }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["nodePath"] = JsonValue.FromString(NodePath ?? string.Empty);
            obj["component"] = JsonValue.FromString(Component ?? string.Empty);
            obj["propertyPath"] = JsonValue.FromString(PropertyPath ?? string.Empty);
            obj["reason"] = JsonValue.FromString(Reason ?? string.Empty);
            obj["rawValue"] = JsonValue.FromString(RawValue ?? string.Empty);
            return obj;
        }
    }

    public sealed class HierarchyPathMap
    {
        public Dictionary<GameObject, string> ObjectToPath { get; } = new Dictionary<GameObject, string>();
        public Dictionary<string, GameObject> PathToObject { get; } = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        public List<GameObject> OrderedObjects { get; } = new List<GameObject>();

        public static HierarchyPathMap Build(GameObject root)
        {
            var map = new HierarchyPathMap();
            if (root == null) return map;

            Traverse(root, root.name, map);
            return map;
        }

        private static void Traverse(GameObject current, string currentPath, HierarchyPathMap map)
        {
            map.ObjectToPath[current] = currentPath;
            map.PathToObject[currentPath] = current;
            map.OrderedObjects.Add(current);

            Transform tr = current.transform;
            int childCount = tr.childCount;
            if (childCount == 0) return;

            var nameTotals = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < childCount; i++)
            {
                string childName = tr.GetChild(i).name;
                nameTotals.TryGetValue(childName, out int count);
                nameTotals[childName] = count + 1;
            }

            var nameSeen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < childCount; i++)
            {
                GameObject child = tr.GetChild(i).gameObject;
                string childName = child.name;
                nameSeen.TryGetValue(childName, out int occIdx);
                nameSeen[childName] = occIdx + 1;

                string segment = nameTotals[childName] > 1
                    ? $"{childName}[{occIdx}]"
                    : childName;

                Traverse(child, $"{currentPath}/{segment}", map);
            }
        }
    }

    /// <summary>
    /// Schema constants, _mod path safety guards, vector/color/curve/gradient JSON helpers,
    /// and persistent asset/internal reference resolution for VfxParamTool.
    /// </summary>
    public static class VfxRecipeSchema
    {
        public const string SchemaVersion = "1.0.0";
        public const string ModSuffix = "_mod";

        public static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Trim().Replace('\\', '/');
        }

        public static bool ArePathsEqual(string a, string b)
        {
            return string.Equals(
                NormalizeAssetPath(a),
                NormalizeAssetPath(b),
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Enforces the hard rule: never overwrite source Prefabs or source Materials.
        /// </summary>
        public static void AssertNotOverwritingSource(string sourcePath, string targetPath, string assetKind)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                throw new ArgumentException($"Target {assetKind} path cannot be empty.", nameof(targetPath));
            }

            if (!string.IsNullOrWhiteSpace(sourcePath) && ArePathsEqual(sourcePath, targetPath))
            {
                throw new InvalidOperationException(
                    $"Safety guard blocked overwriting source {assetKind} '{sourcePath}'. " +
                    $"All imported outputs must write to a separate '{ModSuffix}' copy.");
            }
        }

        public static string BuildModAssetPath(string sourceAssetPath, string overrideDirectory = null)
        {
            string normalizedSource = NormalizeAssetPath(sourceAssetPath);
            string dir = string.IsNullOrWhiteSpace(overrideDirectory)
                ? NormalizeAssetPath(Path.GetDirectoryName(normalizedSource))
                : NormalizeAssetPath(overrideDirectory).TrimEnd('/');

            string stem = Path.GetFileNameWithoutExtension(normalizedSource);
            string ext = Path.GetExtension(normalizedSource);

            string modStem = stem.EndsWith(ModSuffix, StringComparison.OrdinalIgnoreCase)
                ? stem + "_copy"
                : stem + ModSuffix;

            string candidate = string.IsNullOrEmpty(dir)
                ? modStem + ext
                : $"{dir}/{modStem}{ext}";

            AssertNotOverwritingSource(normalizedSource, candidate, "asset");
            return candidate;
        }

        public static string StripModSuffixFromStem(string assetPath)
        {
            string normalized = NormalizeAssetPath(assetPath);
            if (string.IsNullOrEmpty(normalized)) return string.Empty;

            string dir = NormalizeAssetPath(Path.GetDirectoryName(normalized));
            string stem = Path.GetFileNameWithoutExtension(normalized);
            string ext = Path.GetExtension(normalized);

            if (stem.EndsWith(ModSuffix, StringComparison.OrdinalIgnoreCase))
            {
                stem = stem.Substring(0, stem.Length - ModSuffix.Length);
            }

            return string.IsNullOrEmpty(dir) ? stem + ext : $"{dir}/{stem}{ext}";
        }

        public static void EnsureAssetFolderExists(string normalizedAssetDir)
        {
            string dir = NormalizeAssetPath(normalizedAssetDir).TrimEnd('/');
            if (string.IsNullOrEmpty(dir) || AssetDatabase.IsValidFolder(dir))
            {
                return;
            }

            string[] parts = dir.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        public static bool IsProjectPersistentAsset(UnityEngine.Object obj, out string assetPath, out string guid)
        {
            assetPath = string.Empty;
            guid = string.Empty;
            if (obj == null) return false;

            assetPath = NormalizeAssetPath(AssetDatabase.GetAssetPath(obj));
            if (string.IsNullOrEmpty(assetPath)) return false;

            if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal) &&
                !assetPath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                // Built-in resources (e.g. Library/unity default resources, Resources/unity_builtin_extra)
                return false;
            }

            guid = AssetDatabase.AssetPathToGUID(assetPath);
            return !string.IsNullOrEmpty(guid);
        }

        public static JsonValue EncodeObjectReference(
            UnityEngine.Object obj,
            HierarchyPathMap hierarchyMap,
            string ownerNodePath,
            string componentName,
            string propertyPath,
            List<UnsupportedFieldRecord> unsupported)
        {
            if (obj == null)
            {
                return JsonValue.Null;
            }

            // 1. Check if reference points to an object inside the same Prefab hierarchy
            if (hierarchyMap != null)
            {
                if (obj is GameObject go && hierarchyMap.ObjectToPath.TryGetValue(go, out string goPath))
                {
                    var internalRef = JsonValue.CreateObject();
                    internalRef["kind"] = JsonValue.FromString("internal");
                    internalRef["nodePath"] = JsonValue.FromString(goPath);
                    internalRef["objectType"] = JsonValue.FromString("GameObject");
                    return internalRef;
                }

                if (obj is Component comp && comp.gameObject != null &&
                    hierarchyMap.ObjectToPath.TryGetValue(comp.gameObject, out string compNodePath))
                {
                    int compIndex = GetSameTypeComponentIndex(comp);
                    var internalRef = JsonValue.CreateObject();
                    internalRef["kind"] = JsonValue.FromString("internal");
                    internalRef["nodePath"] = JsonValue.FromString(compNodePath);
                    internalRef["objectType"] = JsonValue.FromString(comp.GetType().FullName);
                    internalRef["componentIndex"] = JsonValue.FromInt(compIndex);
                    return internalRef;
                }
            }

            // 2. Check if reference is a project asset with GUID + path
            if (IsProjectPersistentAsset(obj, out string assetPath, out string guid))
            {
                var assetRef = JsonValue.CreateObject();
                assetRef["kind"] = JsonValue.FromString("asset");
                assetRef["guid"] = JsonValue.FromString(guid);
                assetRef["path"] = JsonValue.FromString(assetPath);
                assetRef["objectType"] = JsonValue.FromString(obj.GetType().FullName);
                assetRef["subAssetName"] = JsonValue.FromString(AssetDatabase.IsSubAsset(obj) ? obj.name : string.Empty);
                return assetRef;
            }

            // 3. Built-in or runtime-only reference: record explicitly in unsupported list, never drop silently
            string rawAssetPath = AssetDatabase.GetAssetPath(obj);
            string reason = string.IsNullOrEmpty(rawAssetPath)
                ? "Runtime or scene-external object without persistent asset path."
                : $"Built-in/non-project resource '{rawAssetPath}' cannot be round-tripped by project GUID.";

            unsupported?.Add(new UnsupportedFieldRecord
            {
                NodePath = ownerNodePath,
                Component = componentName,
                PropertyPath = propertyPath,
                Reason = reason,
                RawValue = $"{obj.GetType().Name}:{obj.name} ({rawAssetPath})"
            });

            var unres = JsonValue.CreateObject();
            unres["kind"] = JsonValue.FromString("unsupported");
            unres["name"] = JsonValue.FromString(obj.name);
            unres["objectType"] = JsonValue.FromString(obj.GetType().FullName);
            unres["rawPath"] = JsonValue.FromString(rawAssetPath ?? string.Empty);
            return unres;
        }

        public static bool TryResolveObjectReference(
            JsonValue refJson,
            HierarchyPathMap hierarchyMap,
            Type expectedType,
            out UnityEngine.Object resolved)
        {
            resolved = null;
            if (refJson == null || refJson.Kind == JsonValueKind.Null)
            {
                return true;
            }

            if (refJson.Kind != JsonValueKind.Object)
            {
                return false;
            }

            string kind = refJson["kind"]?.AsString(string.Empty) ?? string.Empty;
            if (kind == "unsupported")
            {
                // Preserve existing reference on component when source was built-in/unsupported
                return false;
            }

            if (kind == "internal")
            {
                string nodePath = refJson["nodePath"]?.AsString(string.Empty);
                string objType = refJson["objectType"]?.AsString(string.Empty);
                if (hierarchyMap == null || string.IsNullOrEmpty(nodePath) ||
                    !hierarchyMap.PathToObject.TryGetValue(nodePath, out GameObject targetGo))
                {
                    return false;
                }

                if (objType == "GameObject")
                {
                    resolved = targetGo;
                    return true;
                }

                int compIndex = refJson["componentIndex"]?.AsInt(0) ?? 0;
                Component[] comps = targetGo.GetComponents<Component>();
                int matchIdx = 0;
                for (int i = 0; i < comps.Length; i++)
                {
                    if (comps[i] == null) continue;
                    if (string.Equals(comps[i].GetType().FullName, objType, StringComparison.Ordinal))
                    {
                        if (matchIdx == compIndex)
                        {
                            resolved = comps[i];
                            return true;
                        }
                        matchIdx++;
                    }
                }

                return false;
            }

            if (kind == "asset")
            {
                string guid = refJson["guid"]?.AsString(string.Empty);
                string path = refJson["path"]?.AsString(string.Empty);
                string subAssetName = refJson["subAssetName"]?.AsString(string.Empty);
                string typeFullName = refJson["objectType"]?.AsString(string.Empty);

                string resolvedPath = !string.IsNullOrEmpty(guid) ? AssetDatabase.GUIDToAssetPath(guid) : string.Empty;
                if (string.IsNullOrEmpty(resolvedPath))
                {
                    resolvedPath = path;
                }

                if (string.IsNullOrEmpty(resolvedPath))
                {
                    return false;
                }

                if (!string.IsNullOrEmpty(subAssetName))
                {
                    UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(resolvedPath);
                    for (int i = 0; i < allAssets.Length; i++)
                    {
                        UnityEngine.Object candidate = allAssets[i];
                        if (candidate == null) continue;
                        if (string.Equals(candidate.name, subAssetName, StringComparison.Ordinal) &&
                            (string.IsNullOrEmpty(typeFullName) ||
                             string.Equals(candidate.GetType().FullName, typeFullName, StringComparison.Ordinal)) &&
                            (expectedType == null || expectedType.IsInstanceOfType(candidate)))
                        {
                            resolved = candidate;
                            return true;
                        }
                    }
                }

                Type loadType = expectedType ?? typeof(UnityEngine.Object);
                UnityEngine.Object loaded = AssetDatabase.LoadAssetAtPath(resolvedPath, loadType);
                if (loaded == null && expectedType != null)
                {
                    UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(resolvedPath);
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null && expectedType.IsInstanceOfType(all[i]))
                        {
                            loaded = all[i];
                            break;
                        }
                    }
                }

                if (loaded != null)
                {
                    resolved = loaded;
                    return true;
                }
            }

            return false;
        }

        private static int GetSameTypeComponentIndex(Component comp)
        {
            Component[] comps = comp.gameObject.GetComponents<Component>();
            int idx = 0;
            Type targetType = comp.GetType();
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] == comp) return idx;
                if (comps[i] != null && comps[i].GetType() == targetType) idx++;
            }

            return 0;
        }

        // --- Compact geometry / color / curve / gradient codecs ---

        public static JsonValue EncodeVector2(Vector2 v)
        {
            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromFloat(v.x));
            a.Add(JsonValue.FromFloat(v.y));
            return a;
        }

        public static Vector2 DecodeVector2(JsonValue j, Vector2 fallback = default)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 2) return fallback;
            return new Vector2(j[0].AsFloat(), j[1].AsFloat());
        }

        public static JsonValue EncodeVector3(Vector3 v)
        {
            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromFloat(v.x));
            a.Add(JsonValue.FromFloat(v.y));
            a.Add(JsonValue.FromFloat(v.z));
            return a;
        }

        public static Vector3 DecodeVector3(JsonValue j, Vector3 fallback = default)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 3) return fallback;
            return new Vector3(j[0].AsFloat(), j[1].AsFloat(), j[2].AsFloat());
        }

        public static JsonValue EncodeVector4(Vector4 v)
        {
            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromFloat(v.x));
            a.Add(JsonValue.FromFloat(v.y));
            a.Add(JsonValue.FromFloat(v.z));
            a.Add(JsonValue.FromFloat(v.w));
            return a;
        }

        public static Vector4 DecodeVector4(JsonValue j, Vector4 fallback = default)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 4) return fallback;
            return new Vector4(j[0].AsFloat(), j[1].AsFloat(), j[2].AsFloat(), j[3].AsFloat());
        }

        public static JsonValue EncodeQuaternion(Quaternion q)
        {
            // Canonicalize quaternion hemisphere so q and -q produce identical deterministic JSON
            if (q.w < 0f || (q.w == 0f && (q.x < 0f || (q.x == 0f && (q.y < 0f || (q.y == 0f && q.z < 0f))))))
            {
                q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            }

            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromFloat(q.x));
            a.Add(JsonValue.FromFloat(q.y));
            a.Add(JsonValue.FromFloat(q.z));
            a.Add(JsonValue.FromFloat(q.w));
            return a;
        }

        public static Quaternion DecodeQuaternion(JsonValue j, Quaternion fallback)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 4) return fallback;
            return new Quaternion(j[0].AsFloat(), j[1].AsFloat(), j[2].AsFloat(), j[3].AsFloat());
        }

        public static JsonValue EncodeColor(Color c)
        {
            // Preserves full HDR float values without clamping
            var a = JsonValue.CreateArray();
            a.Add(JsonValue.FromFloat(c.r));
            a.Add(JsonValue.FromFloat(c.g));
            a.Add(JsonValue.FromFloat(c.b));
            a.Add(JsonValue.FromFloat(c.a));
            return a;
        }

        public static Color DecodeColor(JsonValue j, Color fallback = default)
        {
            if (j == null || j.Kind != JsonValueKind.Array || j.ArrayItems.Count < 4) return fallback;
            return new Color(j[0].AsFloat(), j[1].AsFloat(), j[2].AsFloat(), j[3].AsFloat());
        }

        public static JsonValue EncodeAnimationCurve(AnimationCurve curve)
        {
            if (curve == null) return JsonValue.Null;

            var obj = JsonValue.CreateObject();
            obj["preWrapMode"] = JsonValue.FromString(curve.preWrapMode.ToString());
            obj["postWrapMode"] = JsonValue.FromString(curve.postWrapMode.ToString());

            var keysArr = JsonValue.CreateArray();
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                Keyframe k = keys[i];
                var ko = JsonValue.CreateObject();
                ko["time"] = JsonValue.FromFloat(k.time);
                ko["value"] = JsonValue.FromFloat(k.value);
                ko["inTangent"] = JsonValue.FromFloat(k.inTangent);
                ko["outTangent"] = JsonValue.FromFloat(k.outTangent);
                ko["inWeight"] = JsonValue.FromFloat(k.inWeight);
                ko["outWeight"] = JsonValue.FromFloat(k.outWeight);
                ko["weightedMode"] = JsonValue.FromString(k.weightedMode.ToString());
                keysArr.Add(ko);
            }

            obj["keys"] = keysArr;
            return obj;
        }

        public static AnimationCurve DecodeAnimationCurve(JsonValue j)
        {
            if (j == null || j.Kind != JsonValueKind.Object) return new AnimationCurve();

            var keysJson = j["keys"];
            int count = (keysJson != null && keysJson.Kind == JsonValueKind.Array) ? keysJson.ArrayItems.Count : 0;
            var keys = new Keyframe[count];
            for (int i = 0; i < count; i++)
            {
                JsonValue ko = keysJson[i];
                var k = new Keyframe(
                    ko["time"]?.AsFloat() ?? 0f,
                    ko["value"]?.AsFloat() ?? 0f,
                    ko["inTangent"]?.AsFloat() ?? 0f,
                    ko["outTangent"]?.AsFloat() ?? 0f,
                    ko["inWeight"]?.AsFloat() ?? 0f,
                    ko["outWeight"]?.AsFloat() ?? 0f);

                string wmStr = ko["weightedMode"]?.AsString();
                if (!string.IsNullOrEmpty(wmStr) && Enum.TryParse(wmStr, true, out WeightedMode wm))
                {
                    k.weightedMode = wm;
                }

                keys[i] = k;
            }

            var curve = new AnimationCurve(keys);
            string pre = j["preWrapMode"]?.AsString();
            if (!string.IsNullOrEmpty(pre) && Enum.TryParse(pre, true, out WrapMode preMode))
            {
                curve.preWrapMode = preMode;
            }

            string post = j["postWrapMode"]?.AsString();
            if (!string.IsNullOrEmpty(post) && Enum.TryParse(post, true, out WrapMode postMode))
            {
                curve.postWrapMode = postMode;
            }

            return curve;
        }

        public static JsonValue EncodeGradient(Gradient gradient)
        {
            if (gradient == null) return JsonValue.Null;

            var obj = JsonValue.CreateObject();
            obj["mode"] = JsonValue.FromString(gradient.mode.ToString());
            obj["colorSpace"] = JsonValue.FromString(gradient.colorSpace.ToString());

            var colorKeys = JsonValue.CreateArray();
            GradientColorKey[] cks = gradient.colorKeys;
            for (int i = 0; i < cks.Length; i++)
            {
                var ck = JsonValue.CreateObject();
                ck["time"] = JsonValue.FromFloat(cks[i].time);
                ck["color"] = EncodeColor(cks[i].color);
                colorKeys.Add(ck);
            }

            var alphaKeys = JsonValue.CreateArray();
            GradientAlphaKey[] aks = gradient.alphaKeys;
            for (int i = 0; i < aks.Length; i++)
            {
                var ak = JsonValue.CreateObject();
                ak["time"] = JsonValue.FromFloat(aks[i].time);
                ak["alpha"] = JsonValue.FromFloat(aks[i].alpha);
                alphaKeys.Add(ak);
            }

            obj["colorKeys"] = colorKeys;
            obj["alphaKeys"] = alphaKeys;
            return obj;
        }

        public static Gradient DecodeGradient(JsonValue j)
        {
            var g = new Gradient();
            if (j == null || j.Kind != JsonValueKind.Object) return g;

            string modeStr = j["mode"]?.AsString();
            if (!string.IsNullOrEmpty(modeStr) && Enum.TryParse(modeStr, true, out GradientMode mode))
            {
                g.mode = mode;
            }

            string csStr = j["colorSpace"]?.AsString();
            if (!string.IsNullOrEmpty(csStr) && Enum.TryParse(csStr, true, out ColorSpace cs))
            {
                g.colorSpace = cs;
            }

            var ckArr = j["colorKeys"];
            var akArr = j["alphaKeys"];

            var cks = new GradientColorKey[ckArr != null && ckArr.Kind == JsonValueKind.Array ? ckArr.ArrayItems.Count : 0];
            for (int i = 0; i < cks.Length; i++)
            {
                cks[i] = new GradientColorKey(
                    DecodeColor(ckArr[i]["color"], Color.white),
                    ckArr[i]["time"]?.AsFloat() ?? 0f);
            }

            var aks = new GradientAlphaKey[akArr != null && akArr.Kind == JsonValueKind.Array ? akArr.ArrayItems.Count : 0];
            for (int i = 0; i < aks.Length; i++)
            {
                aks[i] = new GradientAlphaKey(
                    akArr[i]["alpha"]?.AsFloat() ?? 1f,
                    akArr[i]["time"]?.AsFloat() ?? 0f);
            }

            if (cks.Length > 0 || aks.Length > 0)
            {
                g.SetKeys(cks, aks);
            }

            return g;
        }

        public static void SortUnsupportedDeterministic(List<UnsupportedFieldRecord> list)
        {
            if (list == null || list.Count <= 1) return;
            list.Sort((a, b) =>
            {
                int cmp = StringComparer.Ordinal.Compare(a.NodePath, b.NodePath);
                if (cmp != 0) return cmp;
                cmp = StringComparer.Ordinal.Compare(a.Component, b.Component);
                if (cmp != 0) return cmp;
                cmp = StringComparer.Ordinal.Compare(a.PropertyPath, b.PropertyPath);
                if (cmp != 0) return cmp;
                return StringComparer.Ordinal.Compare(a.Reason, b.Reason);
            });
        }
    }
}
