using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Local.VfxCore.Editor.ParamTool;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.MeshGen
{
    /// <summary>
    /// Batchmode CLI entrypoints for Unity -batchmode -executeMethod automation.
    /// Environment variables:
    ///   VFX_MESH_OUT_DIR      - Target Assets/ directory (default: Assets/VFXCore/GeneratedMeshes)
    ///   VFX_MESH_TYPES        - Optional comma-separated subset of VfxMeshType names
    ///   VFX_MESH_REPORT_JSON  - Optional absolute or project-relative path to write generation report JSON
    /// </summary>
    public static class VfxMeshGeneratorCli
    {
        public const string EnvOutDir = "VFX_MESH_OUT_DIR";
        public const string EnvTypes = "VFX_MESH_TYPES";
        public const string EnvReportJson = "VFX_MESH_REPORT_JSON";

        public static void GenerateAllFromEnv()
        {
            try
            {
                string outDir = Environment.GetEnvironmentVariable(EnvOutDir);
                if (string.IsNullOrWhiteSpace(outDir))
                {
                    outDir = VfxMeshGenerator.DefaultOutputDirectory;
                }

                List<VfxMeshType> selectedTypes = ParseTypesEnv(Environment.GetEnvironmentVariable(EnvTypes));
                var batch = VfxMeshGenerator.GenerateAll(
                    outDir,
                    new VfxMeshGenerationConfig(),
                    selectedTypes);

                string reportPath = Environment.GetEnvironmentVariable(EnvReportJson);
                if (!string.IsNullOrWhiteSpace(reportPath))
                {
                    WriteReportJson(reportPath, batch);
                }

                foreach (var item in batch.Items)
                {
                    if (item.Succeeded)
                    {
                        Debug.Log($"[VfxMeshGeneratorCli] OK {item.MeshType} -> {item.AssetPath} " +
                                  $"({item.Validation.VertexCount} verts, {item.Validation.TriangleCount} tris)");
                    }
                    else
                    {
                        Debug.LogError($"[VfxMeshGeneratorCli] FAIL {item.MeshType}: " +
                                       $"{string.Join("; ", item.Validation.Errors)}");
                    }
                }

                if (!batch.AllSucceeded)
                {
                    ExitIfBatchMode(1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VfxMeshGeneratorCli] Unhandled exception: {ex}");
                ExitIfBatchMode(1);
                throw;
            }
        }

        private static List<VfxMeshType> ParseTypesEnv(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var list = new List<VfxMeshType>();
            string[] tokens = raw.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!Enum.TryParse(tokens[i].Trim(), true, out VfxMeshType parsed))
                {
                    throw new ArgumentException($"Unknown VfxMeshType in {EnvTypes}: '{tokens[i]}'");
                }

                if (!list.Contains(parsed))
                {
                    list.Add(parsed);
                }
            }

            return list.Count > 0 ? list : null;
        }

        private static void WriteReportJson(string reportPath, VfxMeshGenerationBatchResult batch)
        {
            var root = JsonValue.CreateObject();
            root["outputDirectory"] = JsonValue.FromString(batch.OutputDirectory);
            root["allSucceeded"] = JsonValue.FromBool(batch.AllSucceeded);

            var itemsArr = JsonValue.CreateArray();
            foreach (var item in batch.Items)
            {
                var obj = JsonValue.CreateObject();
                obj["meshType"] = JsonValue.FromString(item.MeshType.ToString());
                obj["assetPath"] = JsonValue.FromString(item.AssetPath ?? string.Empty);
                obj["createdNew"] = JsonValue.FromBool(item.CreatedNew);
                obj["succeeded"] = JsonValue.FromBool(item.Succeeded);
                obj["vertexCount"] = JsonValue.FromLong(item.Validation?.VertexCount ?? 0);
                obj["triangleCount"] = JsonValue.FromLong(item.Validation?.TriangleCount ?? 0);

                var errorsArr = JsonValue.CreateArray();
                if (item.Validation != null)
                {
                    foreach (string err in item.Validation.Errors)
                    {
                        errorsArr.Add(JsonValue.FromString(err));
                    }

                    var bMin = JsonValue.CreateArray();
                    bMin.Add(JsonValue.FromFloat(item.Validation.BoundsMin.x));
                    bMin.Add(JsonValue.FromFloat(item.Validation.BoundsMin.y));
                    bMin.Add(JsonValue.FromFloat(item.Validation.BoundsMin.z));
                    obj["boundsMin"] = bMin;

                    var bMax = JsonValue.CreateArray();
                    bMax.Add(JsonValue.FromFloat(item.Validation.BoundsMax.x));
                    bMax.Add(JsonValue.FromFloat(item.Validation.BoundsMax.y));
                    bMax.Add(JsonValue.FromFloat(item.Validation.BoundsMax.z));
                    obj["boundsMax"] = bMax;
                }

                obj["errors"] = errorsArr;
                itemsArr.Add(obj);
            }

            root["items"] = itemsArr;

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
