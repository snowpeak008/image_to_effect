using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.MeshGen
{
    public sealed class VfxMeshGenerationItemResult
    {
        public VfxMeshType MeshType { get; set; }
        public string AssetPath { get; set; }
        public bool CreatedNew { get; set; }
        public VfxMeshValidationResult Validation { get; set; }
        public bool Succeeded => Validation != null && Validation.IsValid && !string.IsNullOrEmpty(AssetPath);
    }

    public sealed class VfxMeshGenerationBatchResult
    {
        public string OutputDirectory { get; set; }
        public List<VfxMeshGenerationItemResult> Items { get; } = new List<VfxMeshGenerationItemResult>();

        public bool AllSucceeded
        {
            get
            {
                if (Items.Count == 0) return false;
                for (int i = 0; i < Items.Count; i++)
                {
                    if (!Items[i].Succeeded) return false;
                }
                return true;
            }
        }
    }

    /// <summary>
    /// Asset generator and validator for the 8 standard VFX 3D meshes.
    /// Updates existing .asset files in-place to preserve GUID references across Prefabs.
    /// </summary>
    public static class VfxMeshGenerator
    {
        public const string DefaultOutputDirectory = "Assets/VFXCore/GeneratedMeshes";

        public static readonly VfxMeshType[] AllMeshTypes =
        {
            VfxMeshType.FlameDome,
            VfxMeshType.TaperedCone,
            VfxMeshType.CylinderBeam,
            VfxMeshType.ArcSlash,
            VfxMeshType.ShockwaveRing,
            VfxMeshType.TwistedRibbon,
            VfxMeshType.IceSpikeCrystal,
            VfxMeshType.HemisphereShield
        };

        public static string GetAssetFileName(VfxMeshType type) => $"VFX_{type}.asset";

        public static VfxMeshGenerationBatchResult GenerateAll(
            string outputDirectory = DefaultOutputDirectory,
            VfxMeshGenerationConfig config = null,
            IEnumerable<VfxMeshType> types = null)
        {
            string normalizedDir = NormalizeAssetDirectory(outputDirectory);
            EnsureAssetFolderExists(normalizedDir);
            config ??= new VfxMeshGenerationConfig();

            var batch = new VfxMeshGenerationBatchResult
            {
                OutputDirectory = normalizedDir
            };

            var targetTypes = types ?? AllMeshTypes;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (VfxMeshType type in targetTypes)
                {
                    batch.Items.Add(GenerateSingleInternal(type, normalizedDir, config));
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            return batch;
        }

        public static VfxMeshGenerationItemResult GenerateSingle(
            VfxMeshType type,
            string outputDirectory = DefaultOutputDirectory,
            VfxMeshGenerationConfig config = null)
        {
            string normalizedDir = NormalizeAssetDirectory(outputDirectory);
            EnsureAssetFolderExists(normalizedDir);
            config ??= new VfxMeshGenerationConfig();

            var item = GenerateSingleInternal(type, normalizedDir, config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return item;
        }

        private static VfxMeshGenerationItemResult GenerateSingleInternal(
            VfxMeshType type,
            string normalizedDir,
            VfxMeshGenerationConfig config)
        {
            VfxMeshBuffer buffer = VfxMeshBuilders.Build(type, config);
            VfxMeshValidationResult validation = buffer.Validate();

            var item = new VfxMeshGenerationItemResult
            {
                MeshType = type,
                Validation = validation
            };

            if (!validation.IsValid)
            {
                Debug.LogError($"[VfxMeshGenerator] Validation failed for {type}: {string.Join("; ", validation.Errors)}");
                return item;
            }

            Mesh generatedMesh = buffer.ToUnityMesh();
            if (!IsBoundsFinite(generatedMesh.bounds))
            {
                UnityEngine.Object.DestroyImmediate(generatedMesh);
                validation.Errors.Add("Unity Mesh bounds contain NaN or Infinity after RecalculateBounds().");
                Debug.LogError($"[VfxMeshGenerator] Bounds validation failed for {type}.");
                return item;
            }

            string assetPath = $"{normalizedDir}/{GetAssetFileName(type)}";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(generatedMesh, existing);
                existing.name = buffer.Name;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(generatedMesh);
                item.CreatedNew = false;
            }
            else
            {
                AssetDatabase.CreateAsset(generatedMesh, assetPath);
                item.CreatedNew = true;
            }

            item.AssetPath = assetPath;
            return item;
        }

        public static string NormalizeAssetDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                return DefaultOutputDirectory;
            }

            string cleaned = dir.Trim().Replace('\\', '/').TrimEnd('/');
            if (!cleaned.StartsWith("Assets/", StringComparison.Ordinal) &&
                !string.Equals(cleaned, "Assets", StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Output directory must be inside Assets/ (got '{dir}').",
                    nameof(dir));
            }

            return cleaned;
        }

        public static void EnsureAssetFolderExists(string normalizedAssetDir)
        {
            if (AssetDatabase.IsValidFolder(normalizedAssetDir))
            {
                return;
            }

            string[] parts = normalizedAssetDir.Split('/');
            string current = parts[0]; // "Assets"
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

        private static bool IsBoundsFinite(Bounds b)
        {
            return IsFinite(b.center) && IsFinite(b.extents) && b.extents.x >= 0f && b.extents.y >= 0f && b.extents.z >= 0f;
        }

        private static bool IsFinite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
                   !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
                   !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }
    }
}
