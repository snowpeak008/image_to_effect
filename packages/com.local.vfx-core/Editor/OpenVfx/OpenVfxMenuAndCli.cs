using System;
using System.IO;
using System.Text;
using Local.VfxCore.Editor.ParamTool;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.OpenVfx
{
    /// <summary>
    /// Unity Editor Menu entries for OpenVFX cross-engine .vfxbundle export & compilation.
    /// </summary>
    public static class OpenVfxMenu
    {
        [MenuItem("VFX Core/OpenVFX/Export Selected Prefab to .vfxbundle", priority = 40)]
        public static void ExportSelectedPrefabToBundle()
        {
            string prefabPath = GetSelectedPrefabPath();
            if (string.IsNullOrEmpty(prefabPath))
            {
                EditorUtility.DisplayDialog(
                    "OpenVFX - Export .vfxbundle",
                    "Please select a Prefab asset in the Project window first.",
                    "OK");
                return;
            }

            string stem = Path.GetFileNameWithoutExtension(prefabPath);
            string parentDir = EditorUtility.OpenFolderPanel("Select Parent Directory for .vfxbundle Export", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(parentDir)) return;

            string bundleDir = Path.Combine(parentDir, OpenVfxSchemaConstants.SanitizeIdentifier(stem, "fx_export") + ".vfxbundle");
            OpenVfxExportResult res = OpenVfxBundleExporter.ExportPrefabToBundle(prefabPath, bundleDir);

            Debug.Log($"[OpenVFX] Exported '{res.SourcePrefabPath}' -> '{res.OutputBundleDir}' " +
                      $"({res.LayerCount} layers, {res.MaterialCount} materials, {res.MeshCount} meshes, {res.TextureCount} textures, {res.Warnings.Count} warnings).");

            if (res.Warnings.Count > 0)
            {
                Debug.LogWarning("[OpenVFX] Export warnings:\n- " + string.Join("\n- ", res.Warnings));
            }
        }

        [MenuItem("VFX Core/OpenVFX/Compile .vfxbundle to Prefab", priority = 41)]
        public static void CompileBundleToPrefab()
        {
            string bundleDir = EditorUtility.OpenFolderPanel("Select .vfxbundle Directory (containing vfx_spec.v1.json)", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(bundleDir)) return;

            string specFile = Path.Combine(bundleDir, OpenVfxSchemaConstants.SpecFileName);
            if (!File.Exists(specFile))
            {
                EditorUtility.DisplayDialog(
                    "OpenVFX - Compile .vfxbundle",
                    $"Selected directory does not contain '{OpenVfxSchemaConstants.SpecFileName}'.",
                    "OK");
                return;
            }

            string folderName = Path.GetFileName(bundleDir.TrimEnd('/', '\\'));
            if (folderName.EndsWith(".vfxbundle", StringComparison.OrdinalIgnoreCase))
            {
                folderName = folderName.Substring(0, folderName.Length - ".vfxbundle".Length);
            }
            string outAssetDir = "Assets/OpenVFXCompiled/" + OpenVfxSchemaConstants.SanitizeIdentifier(folderName, "fx_compiled");

            OpenVfxCompileResult res = OpenVfxBundleCompiler.CompileBundle(bundleDir, outAssetDir);
            Debug.Log($"[OpenVFX] Compiled '{res.InputBundleDir}' -> '{res.OutputPrefabPath}' " +
                      $"(style='{res.AppliedStyleProfile}', {res.CreatedMaterialPaths.Count} materials, {res.ImportedMeshPaths.Count} meshes, {res.ImportedTexturePaths.Count} textures, {res.Warnings.Count} warnings).");

            if (res.Warnings.Count > 0)
            {
                Debug.LogWarning("[OpenVFX] Compile warnings:\n- " + string.Join("\n- ", res.Warnings));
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
    /// Batchmode CLI entrypoints for Unity.exe -batchmode -quit -executeMethod automation (e.g. u6_cli.py).
    ///
    /// ExportBundleFromEnv:
    ///   OPENVFX_PREFAB          (required) Assets/.../MyVfx.prefab
    ///   OPENVFX_OUT_BUNDLE      (required) Output .vfxbundle/ directory path
    ///   OPENVFX_STYLE_PROFILE   (optional) anime_cel | ink_wash | cyber_glitch | stylized_pbr
    ///   OPENVFX_CATEGORY        (optional) burst | slash | projectile | beam | shield | aura | impact | decal | ambient | ui | custom
    ///   OPENVFX_REPORT_JSON     (optional) Deterministic JSON summary report output path
    ///
    /// CompileBundleFromEnv:
    ///   OPENVFX_IN_BUNDLE       (required) Input .vfxbundle/ directory (or vfx_spec.v1.json path)
    ///   OPENVFX_OUT_ASSET_DIR   (required) Output Unity Assets/... directory
    ///   OPENVFX_STYLE_OVERRIDE  (optional) anime_cel | ink_wash | cyber_glitch | stylized_pbr
    ///   OPENVFX_PREFAB_NAME     (optional) Override output Prefab stem name
    ///   OPENVFX_REPORT_JSON     (optional) Deterministic JSON summary report output path
    /// </summary>
    public static class OpenVfxCli
    {
        public const string EnvPrefab = "OPENVFX_PREFAB";
        public const string EnvOutBundle = "OPENVFX_OUT_BUNDLE";
        public const string EnvInBundle = "OPENVFX_IN_BUNDLE";
        public const string EnvOutAssetDir = "OPENVFX_OUT_ASSET_DIR";
        public const string EnvStyleOverride = "OPENVFX_STYLE_OVERRIDE";
        public const string EnvStyleProfile = "OPENVFX_STYLE_PROFILE";
        public const string EnvCategory = "OPENVFX_CATEGORY";
        public const string EnvPrefabName = "OPENVFX_PREFAB_NAME";
        public const string EnvReportJson = "OPENVFX_REPORT_JSON";

        public static void ExportBundleFromEnv()
        {
            try
            {
                string prefabPath = RequireEnv(EnvPrefab);
                string outBundleDir = RequireEnv(EnvOutBundle);

                var options = new OpenVfxExportOptions
                {
                    StyleProfile = Environment.GetEnvironmentVariable(EnvStyleProfile) ?? OpenVfxSchemaConstants.StyleStylizedPbr,
                    Category = Environment.GetEnvironmentVariable(EnvCategory)
                };

                OpenVfxExportResult res = OpenVfxBundleExporter.ExportPrefabToBundle(prefabPath, outBundleDir, options);

                string reportPath = Environment.GetEnvironmentVariable(EnvReportJson);
                if (!string.IsNullOrWhiteSpace(reportPath))
                {
                    WriteExportReport(reportPath.Trim(), res);
                }

                Debug.Log($"[OpenVfxCli] ExportBundleFromEnv OK: '{res.SourcePrefabPath}' -> '{res.OutputBundleDir}' " +
                          $"({res.LayerCount} layers, {res.MaterialCount} materials, {res.MeshCount} meshes, {res.TextureCount} textures, {res.Warnings.Count} warnings).");

                if (res.Warnings.Count > 0)
                {
                    Debug.LogWarning("[OpenVfxCli] Export warnings:\n- " + string.Join("\n- ", res.Warnings));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[OpenVfxCli] ExportBundleFromEnv FAILED: {ex}");
                ExitIfBatchMode(1);
                throw;
            }
        }

        public static void CompileBundleFromEnv()
        {
            try
            {
                string inBundleDir = RequireEnv(EnvInBundle);
                string outAssetDir = RequireEnv(EnvOutAssetDir);

                var options = new OpenVfxCompileOptions
                {
                    StyleOverride = Environment.GetEnvironmentVariable(EnvStyleOverride),
                    PrefabNameOverride = Environment.GetEnvironmentVariable(EnvPrefabName)
                };

                OpenVfxCompileResult res = OpenVfxBundleCompiler.CompileBundle(inBundleDir, outAssetDir, options);

                string reportPath = Environment.GetEnvironmentVariable(EnvReportJson);
                if (!string.IsNullOrWhiteSpace(reportPath))
                {
                    WriteCompileReport(reportPath.Trim(), res);
                }

                Debug.Log($"[OpenVfxCli] CompileBundleFromEnv OK: '{res.InputBundleDir}' -> '{res.OutputPrefabPath}' " +
                          $"(style='{res.AppliedStyleProfile}', {res.CreatedMaterialPaths.Count} materials, {res.ImportedMeshPaths.Count} meshes, {res.ImportedTexturePaths.Count} textures, {res.Warnings.Count} warnings).");

                if (res.Warnings.Count > 0)
                {
                    Debug.LogWarning("[OpenVfxCli] Compile warnings:\n- " + string.Join("\n- ", res.Warnings));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[OpenVfxCli] CompileBundleFromEnv FAILED: {ex}");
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

        private static void WriteExportReport(string reportPath, OpenVfxExportResult res)
        {
            var root = JsonValue.CreateObject();
            root["status"] = JsonValue.FromString("ok");
            root["sourcePrefabPath"] = JsonValue.FromString(res.SourcePrefabPath ?? string.Empty);
            root["outputBundleDir"] = JsonValue.FromString(res.OutputBundleDir ?? string.Empty);
            root["specJsonPath"] = JsonValue.FromString(res.SpecJsonPath ?? string.Empty);
            root["layerCount"] = JsonValue.FromInt(res.LayerCount);
            root["materialCount"] = JsonValue.FromInt(res.MaterialCount);
            root["meshCount"] = JsonValue.FromInt(res.MeshCount);
            root["textureCount"] = JsonValue.FromInt(res.TextureCount);

            var warnArr = JsonValue.CreateArray();
            for (int i = 0; i < res.Warnings.Count; i++) warnArr.Add(JsonValue.FromString(res.Warnings[i]));
            root["warnings"] = warnArr;

            WriteJsonFile(reportPath, root);
        }

        private static void WriteCompileReport(string reportPath, OpenVfxCompileResult res)
        {
            var root = JsonValue.CreateObject();
            root["status"] = JsonValue.FromString("ok");
            root["inputBundleDir"] = JsonValue.FromString(res.InputBundleDir ?? string.Empty);
            root["outputAssetDir"] = JsonValue.FromString(res.OutputAssetDir ?? string.Empty);
            root["outputPrefabPath"] = JsonValue.FromString(res.OutputPrefabPath ?? string.Empty);
            root["appliedStyleProfile"] = JsonValue.FromString(res.AppliedStyleProfile ?? string.Empty);

            var mats = JsonValue.CreateArray();
            for (int i = 0; i < res.CreatedMaterialPaths.Count; i++) mats.Add(JsonValue.FromString(res.CreatedMaterialPaths[i]));
            root["materials"] = mats;

            var meshes = JsonValue.CreateArray();
            for (int i = 0; i < res.ImportedMeshPaths.Count; i++) meshes.Add(JsonValue.FromString(res.ImportedMeshPaths[i]));
            root["meshes"] = meshes;

            var texs = JsonValue.CreateArray();
            for (int i = 0; i < res.ImportedTexturePaths.Count; i++) texs.Add(JsonValue.FromString(res.ImportedTexturePaths[i]));
            root["textures"] = texs;

            var warnArr = JsonValue.CreateArray();
            for (int i = 0; i < res.Warnings.Count; i++) warnArr.Add(JsonValue.FromString(res.Warnings[i]));
            root["warnings"] = warnArr;

            WriteJsonFile(reportPath, root);
        }

        private static void WriteJsonFile(string reportPath, JsonValue root)
        {
            string dir = Path.GetDirectoryName(reportPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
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
