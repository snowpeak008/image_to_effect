using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.ParamTool
{
    /// <summary>
    /// Unity Editor Menu entries for VfxParamTool.
    /// </summary>
    public static class VfxParamToolMenu
    {
        [MenuItem("VFX Core/Param Tool/Export Selected", priority = 20)]
        public static void ExportSelected()
        {
            string prefabPath = GetSelectedPrefabPath();
            if (string.IsNullOrEmpty(prefabPath))
            {
                EditorUtility.DisplayDialog(
                    "VfxParamTool - Export",
                    "Please select a Prefab asset in the Project window first.",
                    "OK");
                return;
            }

            string defaultDir = Path.GetDirectoryName(Path.GetFullPath(prefabPath));
            string defaultName = Path.GetFileNameWithoutExtension(prefabPath) + ".vfxrecipe.json";
            string outPath = EditorUtility.SaveFilePanel("Export VFX Recipe JSON", defaultDir, defaultName, "json");
            if (string.IsNullOrEmpty(outPath)) return;

            var res = VfxParamExporter.ExportPrefabToFile(prefabPath, outPath);
            Debug.Log($"[VfxParamTool] Exported '{res.SourcePrefabPath}' -> '{res.OutputJsonPath}' " +
                      $"({res.NodeCount} nodes, {res.MaterialCount} materials, {res.UnsupportedCount} unsupported).");
        }

        [MenuItem("VFX Core/Param Tool/Import JSON", priority = 21)]
        public static void ImportJson()
        {
            string jsonPath = EditorUtility.OpenFilePanel("Import VFX Recipe JSON", Application.dataPath, "json");
            if (string.IsNullOrEmpty(jsonPath)) return;

            var res = VfxParamImporter.ImportFromFile(jsonPath);
            Debug.Log($"[VfxParamTool] Imported '{jsonPath}' -> '{res.OutputPrefabPath}' " +
                      $"({res.MaterialKeyToOutputPath.Count} _mod materials, {res.Warnings.Count} warnings).");

            if (res.Warnings.Count > 0)
            {
                Debug.LogWarning("[VfxParamTool] Import warnings:\n- " + string.Join("\n- ", res.Warnings));
            }
        }

        [MenuItem("VFX Core/Param Tool/Round-Trip Verify", priority = 22)]
        public static void RoundTripVerify()
        {
            string prefabPath = GetSelectedPrefabPath();
            if (string.IsNullOrEmpty(prefabPath))
            {
                EditorUtility.DisplayDialog(
                    "VfxParamTool - Round-Trip Verify",
                    "Please select a Prefab asset in the Project window first.",
                    "OK");
                return;
            }

            var res = VfxParamRoundTrip.Verify(prefabPath, null, false);
            if (res.Passed)
            {
                Debug.Log($"[VfxParamTool] Round-Trip PASS (0 diffs): '{res.SourcePrefabPath}' -> '{res.ModPrefabPath}'.");
            }
            else
            {
                Debug.LogError($"[VfxParamTool] Round-Trip FAIL ({res.Diffs.Count} diffs) for '{res.SourcePrefabPath}':\n- " +
                               string.Join("\n- ", res.Diffs));
            }
        }

        private static string GetSelectedPrefabPath()
        {
            UnityEngine.Object active = Selection.activeObject;
            if (active == null) return string.Empty;

            string path = AssetDatabase.GetAssetPath(active);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return path;
        }
    }

    /// <summary>
    /// Batchmode CLI entrypoints for Unity.exe -batchmode -executeMethod automation (e.g. u6_cli).
    ///
    /// ExportFromEnv:
    ///   VFX_PARAM_PREFAB          (required) Assets/.../MyVfx.prefab
    ///   VFX_PARAM_JSON            (optional) Output JSON file path
    ///
    /// ImportFromEnv:
    ///   VFX_PARAM_JSON            (required) Input recipe JSON file path
    ///   VFX_PARAM_SOURCE_PREFAB   (optional) Override source prefab path
    ///   VFX_PARAM_OUT_PREFAB      (optional) Output _mod.prefab path (never equals source)
    ///   VFX_PARAM_OUT_MAT_DIR     (optional) Output Assets/ folder for _mod.mat copies
    ///
    /// RoundTripFromEnv:
    ///   VFX_PARAM_PREFAB          (required) Assets/.../MyVfx.prefab
    ///   VFX_PARAM_WORK_DIR        (optional) Directory to write exportA.json, exportB.json, roundtrip_report.json
    ///   VFX_PARAM_CLEANUP         (optional) "true" to delete generated _mod assets after verification
    /// </summary>
    public static class VfxParamToolCli
    {
        public const string EnvPrefab = "VFX_PARAM_PREFAB";
        public const string EnvJson = "VFX_PARAM_JSON";
        public const string EnvSourcePrefab = "VFX_PARAM_SOURCE_PREFAB";
        public const string EnvOutPrefab = "VFX_PARAM_OUT_PREFAB";
        public const string EnvOutMatDir = "VFX_PARAM_OUT_MAT_DIR";
        public const string EnvWorkDir = "VFX_PARAM_WORK_DIR";
        public const string EnvCleanup = "VFX_PARAM_CLEANUP";

        public static void ExportFromEnv()
        {
            try
            {
                string prefabPath = RequireEnv(EnvPrefab);
                string jsonPath = Environment.GetEnvironmentVariable(EnvJson);
                if (string.IsNullOrWhiteSpace(jsonPath))
                {
                    string stem = Path.GetFileNameWithoutExtension(prefabPath);
                    string dir = Path.GetDirectoryName(Path.GetFullPath(prefabPath));
                    jsonPath = Path.Combine(dir ?? ".", $"{stem}.vfxrecipe.json");
                }

                var res = VfxParamExporter.ExportPrefabToFile(prefabPath, jsonPath);
                Debug.Log($"[VfxParamToolCli] ExportFromEnv OK: '{res.SourcePrefabPath}' -> '{res.OutputJsonPath}' " +
                          $"({res.NodeCount} nodes, {res.MaterialCount} materials, {res.UnsupportedCount} unsupported).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VfxParamToolCli] ExportFromEnv FAILED: {ex}");
                ExitIfBatchMode(1);
                throw;
            }
        }

        public static void ImportFromEnv()
        {
            try
            {
                string jsonPath = RequireEnv(EnvJson);
                var options = new VfxImportOptions
                {
                    SourcePrefabPathOverride = Environment.GetEnvironmentVariable(EnvSourcePrefab),
                    TargetPrefabPath = Environment.GetEnvironmentVariable(EnvOutPrefab),
                    TargetMaterialDirectory = Environment.GetEnvironmentVariable(EnvOutMatDir)
                };

                var res = VfxParamImporter.ImportFromFile(jsonPath, options);
                Debug.Log($"[VfxParamToolCli] ImportFromEnv OK: '{jsonPath}' -> '{res.OutputPrefabPath}' " +
                          $"({res.MaterialKeyToOutputPath.Count} _mod materials, {res.Warnings.Count} warnings).");

                if (res.Warnings.Count > 0)
                {
                    Debug.LogWarning("[VfxParamToolCli] Import warnings:\n- " + string.Join("\n- ", res.Warnings));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VfxParamToolCli] ImportFromEnv FAILED: {ex}");
                ExitIfBatchMode(1);
                throw;
            }
        }

        public static void RoundTripFromEnv()
        {
            try
            {
                string prefabPath = RequireEnv(EnvPrefab);
                string workDir = Environment.GetEnvironmentVariable(EnvWorkDir);
                bool cleanup = string.Equals(
                    Environment.GetEnvironmentVariable(EnvCleanup),
                    "true",
                    StringComparison.OrdinalIgnoreCase);

                var res = VfxParamRoundTrip.Verify(prefabPath, workDir, cleanup);

                if (!string.IsNullOrWhiteSpace(workDir))
                {
                    WriteRoundTripReport(Path.Combine(workDir, "roundtrip_report.json"), res);
                }

                if (res.Passed)
                {
                    Debug.Log($"[VfxParamToolCli] RoundTripFromEnv PASS (0 diffs): '{res.SourcePrefabPath}' -> '{res.ModPrefabPath}'.");
                }
                else
                {
                    Debug.LogError($"[VfxParamToolCli] RoundTripFromEnv FAIL ({res.Diffs.Count} diffs):\n- " +
                                   string.Join("\n- ", res.Diffs));
                    ExitIfBatchMode(1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VfxParamToolCli] RoundTripFromEnv FAILED: {ex}");
                ExitIfBatchMode(1);
                throw;
            }
        }

        private static string RequireEnv(string envName)
        {
            string val = Environment.GetEnvironmentVariable(envName);
            if (string.IsNullOrWhiteSpace(val))
            {
                throw new ArgumentException($"Required environment variable '{envName}' is not set.");
            }
            return val.Trim();
        }

        private static void WriteRoundTripReport(string reportPath, VfxRoundTripResult res)
        {
            var root = JsonValue.CreateObject();
            root["passed"] = JsonValue.FromBool(res.Passed);
            root["sourcePrefabPath"] = JsonValue.FromString(res.SourcePrefabPath ?? string.Empty);
            root["modPrefabPath"] = JsonValue.FromString(res.ModPrefabPath ?? string.Empty);
            root["exportJsonAPath"] = JsonValue.FromString(res.ExportJsonAPath ?? string.Empty);
            root["exportJsonBPath"] = JsonValue.FromString(res.ExportJsonBPath ?? string.Empty);

            var diffsArr = JsonValue.CreateArray();
            for (int i = 0; i < res.Diffs.Count; i++) diffsArr.Add(JsonValue.FromString(res.Diffs[i]));
            root["diffs"] = diffsArr;

            var warnArr = JsonValue.CreateArray();
            for (int i = 0; i < res.Warnings.Count; i++) warnArr.Add(JsonValue.FromString(res.Warnings[i]));
            root["warnings"] = warnArr;

            File.WriteAllText(reportPath, DeterministicJson.Serialize(root, true), new UTF8Encoding(false));
        }

        private static void ExitIfBatchMode(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }
    }
}
