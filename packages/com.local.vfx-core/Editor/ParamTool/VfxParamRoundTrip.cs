using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;

namespace Local.VfxCore.Editor.ParamTool
{
    public sealed class VfxRoundTripResult
    {
        public bool Passed => Diffs.Count == 0;
        public string SourcePrefabPath { get; set; }
        public string ModPrefabPath { get; set; }
        public string ExportJsonAPath { get; set; }
        public string ExportJsonBPath { get; set; }
        public List<string> Diffs { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Verifies lossless deterministic round-trip:
    ///   Source Prefab -> JSON A -> Import (*_mod.prefab + *_mod.mat) -> Export JSON B
    /// Canonicalized JSON A and JSON B must have zero diffs.
    /// </summary>
    public static class VfxParamRoundTrip
    {
        public static VfxRoundTripResult Verify(
            string sourcePrefabPath,
            string workDirectory = null,
            bool cleanupModAssets = false)
        {
            string normalizedSource = VfxRecipeSchema.NormalizeAssetPath(sourcePrefabPath);
            VfxExportResult exportA = VfxParamExporter.ExportPrefab(normalizedSource);

            string jsonAPath = null;
            string jsonBPath = null;
            if (!string.IsNullOrWhiteSpace(workDirectory))
            {
                Directory.CreateDirectory(workDirectory);
                string stem = Path.GetFileNameWithoutExtension(normalizedSource);
                jsonAPath = Path.Combine(workDirectory, $"{stem}.exportA.json");
                jsonBPath = Path.Combine(workDirectory, $"{stem}.exportB.json");
                File.WriteAllText(jsonAPath, exportA.JsonText, new UTF8Encoding(false));
            }

            VfxImportResult importRes = VfxParamImporter.ImportFromJson(exportA.Document);
            VfxExportResult exportB = VfxParamExporter.ExportPrefab(importRes.OutputPrefabPath);

            if (!string.IsNullOrWhiteSpace(jsonBPath))
            {
                File.WriteAllText(jsonBPath, exportB.JsonText, new UTF8Encoding(false));
            }

            var result = new VfxRoundTripResult
            {
                SourcePrefabPath = normalizedSource,
                ModPrefabPath = importRes.OutputPrefabPath,
                ExportJsonAPath = jsonAPath,
                ExportJsonBPath = jsonBPath
            };
            result.Warnings.AddRange(importRes.Warnings);

            List<string> diffs = CompareNormalizedDocuments(exportA.Document, exportB.Document);
            result.Diffs.AddRange(diffs);

            if (cleanupModAssets)
            {
                if (!string.IsNullOrEmpty(importRes.OutputPrefabPath) &&
                    !VfxRecipeSchema.ArePathsEqual(importRes.OutputPrefabPath, normalizedSource))
                {
                    AssetDatabase.DeleteAsset(importRes.OutputPrefabPath);
                }

                foreach (var kv in importRes.MaterialKeyToOutputPath)
                {
                    if (!string.IsNullOrEmpty(kv.Value))
                    {
                        AssetDatabase.DeleteAsset(kv.Value);
                    }
                }

                AssetDatabase.Refresh();
            }

            return result;
        }

        /// <summary>
        /// Pure deterministic comparison of two recipe JSON documents.
        /// Strips only expected _mod identity metadata (meta paths/GUIDs and material file path/GUID/name suffix)
        /// while strictly verifying every node, component, curve, gradient, shader property, keyword, and unsupported entry.
        /// </summary>
        public static List<string> CompareNormalizedDocuments(JsonValue docA, JsonValue docB)
        {
            JsonValue normA = NormalizeForRoundTripComparison(docA);
            JsonValue normB = NormalizeForRoundTripComparison(docB);

            var diffs = new List<string>();
            DiffValues("$", normA, normB, diffs);
            return diffs;
        }

        public static JsonValue NormalizeForRoundTripComparison(JsonValue doc)
        {
            if (doc == null || doc.Kind != JsonValueKind.Object) return JsonValue.Null;

            JsonValue clone = doc.DeepClone();

            // Strip source prefab path/guid identity because docB was exported from *_mod.prefab
            if (clone.TryGetProperty("meta", out JsonValue meta) && meta.Kind == JsonValueKind.Object)
            {
                meta.ObjectItems.Remove("sourcePrefabPath");
                meta.ObjectItems.Remove("sourcePrefabGuid");
            }

            // Strip material asset path/guid/name suffix because docB references *_mod.mat copies
            if (clone.TryGetProperty("materials", out JsonValue mats) && mats.Kind == JsonValueKind.Object)
            {
                foreach (var kv in mats.ObjectItems)
                {
                    if (kv.Value != null && kv.Value.Kind == JsonValueKind.Object)
                    {
                        kv.Value.ObjectItems.Remove("originalAssetPath");
                        kv.Value.ObjectItems.Remove("originalGuid");
                        if (kv.Value.TryGetProperty("name", out JsonValue nameVal) && nameVal.Kind == JsonValueKind.String)
                        {
                            string matName = nameVal.StringValue;
                            if (matName.EndsWith(VfxRecipeSchema.ModSuffix, StringComparison.OrdinalIgnoreCase))
                            {
                                kv.Value["name"] = JsonValue.FromString(
                                    matName.Substring(0, matName.Length - VfxRecipeSchema.ModSuffix.Length));
                            }
                        }
                    }
                }
            }

            // Root GameObject name on *_mod.prefab matches the saved asset filename ("Foo_mod") instead of "Foo"
            if (clone.TryGetProperty("nodes", out JsonValue nodes) &&
                nodes.Kind == JsonValueKind.Array &&
                nodes.ArrayItems.Count > 0 &&
                nodes[0].Kind == JsonValueKind.Object)
            {
                string rawRootName = nodes[0]["name"]?.AsString(string.Empty) ?? string.Empty;
                if (rawRootName.EndsWith(VfxRecipeSchema.ModSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    string strippedRoot = rawRootName.Substring(0, rawRootName.Length - VfxRecipeSchema.ModSuffix.Length);
                    RewriteRootPrefixInNodes(clone, rawRootName, strippedRoot);
                }
            }

            return clone;
        }

        private static void RewriteRootPrefixInNodes(JsonValue doc, string fromRoot, string toRoot)
        {
            string fromSlash = fromRoot + "/";
            string toSlash = toRoot + "/";

            string RewritePath(string p)
            {
                if (string.Equals(p, fromRoot, StringComparison.Ordinal)) return toRoot;
                if (p != null && p.StartsWith(fromSlash, StringComparison.Ordinal))
                {
                    return toSlash + p.Substring(fromSlash.Length);
                }
                return p;
            }

            void Walk(JsonValue v)
            {
                if (v == null) return;
                if (v.Kind == JsonValueKind.Array)
                {
                    for (int i = 0; i < v.ArrayItems.Count; i++) Walk(v[i]);
                }
                else if (v.Kind == JsonValueKind.Object)
                {
                    var keys = new List<string>(v.ObjectItems.Keys);
                    for (int i = 0; i < keys.Count; i++)
                    {
                        string k = keys[i];
                        JsonValue child = v[k];
                        if ((k == "path" || k == "nodePath") && child.Kind == JsonValueKind.String)
                        {
                            v[k] = JsonValue.FromString(RewritePath(child.StringValue));
                        }
                        else
                        {
                            Walk(child);
                        }
                    }
                }
            }

            if (doc.TryGetProperty("nodes", out JsonValue nodes) && nodes.Kind == JsonValueKind.Array && nodes.ArrayItems.Count > 0)
            {
                nodes[0]["name"] = JsonValue.FromString(toRoot);
                Walk(nodes);
            }

            if (doc.TryGetProperty("unsupported", out JsonValue unsupported))
            {
                Walk(unsupported);
            }
        }

        private static void DiffValues(string path, JsonValue a, JsonValue b, List<string> diffs)
        {
            if (diffs.Count >= 64) return;

            if (a == null && b == null) return;
            if (a == null || b == null)
            {
                diffs.Add($"{path}: expected {FormatBrief(a)}, got {FormatBrief(b)}");
                return;
            }

            if (a.Kind != b.Kind)
            {
                // Allow Integer vs Number if numerically equal
                if ((a.Kind == JsonValueKind.Integer || a.Kind == JsonValueKind.Number) &&
                    (b.Kind == JsonValueKind.Integer || b.Kind == JsonValueKind.Number) &&
                    Math.Abs(a.AsDouble() - b.AsDouble()) <= 1e-6d)
                {
                    return;
                }

                diffs.Add($"{path}: type mismatch ({a.Kind} vs {b.Kind}): {FormatBrief(a)} vs {FormatBrief(b)}");
                return;
            }

            switch (a.Kind)
            {
                case JsonValueKind.Null:
                    break;

                case JsonValueKind.Bool:
                    if (a.BoolValue != b.BoolValue)
                        diffs.Add($"{path}: {a.BoolValue} != {b.BoolValue}");
                    break;

                case JsonValueKind.Integer:
                    if (a.LongValue != b.LongValue)
                        diffs.Add($"{path}: {a.LongValue} != {b.LongValue}");
                    break;

                case JsonValueKind.Number:
                    if (DeterministicJson.Serialize(a, false) != DeterministicJson.Serialize(b, false))
                        diffs.Add($"{path}: {DeterministicJson.Serialize(a, false)} != {DeterministicJson.Serialize(b, false)}");
                    break;

                case JsonValueKind.String:
                    if (!string.Equals(a.StringValue, b.StringValue, StringComparison.Ordinal))
                        diffs.Add($"{path}: \"{a.StringValue}\" != \"{b.StringValue}\"");
                    break;

                case JsonValueKind.Array:
                    if (a.ArrayItems.Count != b.ArrayItems.Count)
                    {
                        diffs.Add($"{path}: array length {a.ArrayItems.Count} != {b.ArrayItems.Count}");
                        return;
                    }

                    for (int i = 0; i < a.ArrayItems.Count; i++)
                    {
                        DiffValues($"{path}[{i}]", a[i], b[i], diffs);
                    }
                    break;

                case JsonValueKind.Object:
                    foreach (var kv in a.ObjectItems)
                    {
                        if (!b.ObjectItems.ContainsKey(kv.Key))
                        {
                            diffs.Add($"{path}.{kv.Key}: missing in round-trip output");
                        }
                    }

                    foreach (var kv in b.ObjectItems)
                    {
                        if (!a.ObjectItems.ContainsKey(kv.Key))
                        {
                            diffs.Add($"{path}.{kv.Key}: unexpected extra key in round-trip output");
                        }
                    }

                    foreach (var kv in a.ObjectItems)
                    {
                        if (b.ObjectItems.TryGetValue(kv.Key, out JsonValue bVal))
                        {
                            DiffValues($"{path}.{kv.Key}", kv.Value, bVal, diffs);
                        }
                    }
                    break;
            }
        }

        private static string FormatBrief(JsonValue v)
        {
            if (v == null) return "<null-ref>";
            string s = DeterministicJson.Serialize(v, false);
            return s.Length > 80 ? s.Substring(0, 77) + "..." : s;
        }
    }
}
