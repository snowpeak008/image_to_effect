using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXForge.Editor.Layer2
{
    /// <summary>
    /// Target Unity render pipeline classification detected automatically by <see cref="VfxAutoMaterializer"/>.
    /// </summary>
    public enum VfxRenderPipelineKind
    {
        Unity6_URP17 = 0,
        Unity2022_URP14 = 1,
        BuiltIn = 2
    }

    /// <summary>
    /// Logical VFX-Forge shader role mapped dynamically to URP 17, URP 14, or Built-in RP shaders.
    /// </summary>
    public enum VfxShaderKind
    {
        SixWayLitMV = 0,
        ArchetypeMeshErosion = 1,
        SurfaceImpactDecal = 2,
        LitDebris = 3,
        ParticlesUnlit = 4
    }

    [Serializable]
    public class VfxMaterializeSummary
    {
        public VfxRenderPipelineKind detectedPipeline;
        public string searchRoot;
        public int totalJsonFound;
        public int succeededCount;
        public int skippedCount;
        public int failedCount;
        public List<VfxCompileResult> results = new List<VfxCompileResult>();
        public List<string> skippedPaths = new List<string>();
    }

    /// <summary>
    /// Out-of-the-box Unity v2.0 Auto-Materializer for pure-JSON / UPM / unitypackage workflows.
    /// Automatically detects whether the host Unity project runs Unity 6 URP 17, Unity 2022 LTS URP 14,
    /// or Built-in Render Pipeline, remaps shaders seamlessly, and materializes imported JSON recipes
    /// into native Materials, BoundedStyleProfiles, VfxRecipeAssets, and ready-to-use Prefabs.
    /// </summary>
    public static class VfxAutoMaterializer
    {
        public const string ShaderUrp17_6Way = "VFXForge/URP17/6WayLitMV";
        public const string ShaderUrp17_Erosion = "VFXForge/URP17/ArchetypeMeshErosion";
        public const string ShaderUrp17_Decal = "VFXForge/URP17/GroundCraterDecal";

        public const string ShaderUrp14_6Way = "VFXForge/URP14/6WayLitMV";
        public const string ShaderUrp14_Erosion = "VFXForge/URP14/ArchetypeMeshErosion";
        public const string ShaderUrp14_Decal = "VFXForge/URP14/SurfaceImpactDecal";

        public const string ShaderBuiltIn_6Way = "VFXForge/BuiltIn/6WayLitMV";
        public const string ShaderBuiltIn_Erosion = "VFXForge/BuiltIn/ArchetypeMeshErosion";
        public const string ShaderBuiltIn_Decal = "VFXForge/BuiltIn/SurfaceImpactDecal";

        private static VfxRenderPipelineKind? _pipelineOverrideForSession;

        /// <summary>
        /// Optional override used during batch materialization or unit tests. Null uses live project detection.
        /// </summary>
        internal static VfxRenderPipelineKind? PipelineOverrideForSession
        {
            get => _pipelineOverrideForSession;
            set => _pipelineOverrideForSession = value;
        }

        /// <summary>
        /// Detects the active render pipeline of the current Unity project without throwing across Unity 2022.3+ and Unity 6000.x.
        /// </summary>
        public static VfxRenderPipelineKind DetectActiveRenderPipeline()
        {
            if (_pipelineOverrideForSession.HasValue)
            {
                return _pipelineOverrideForSession.Value;
            }

            RenderPipelineAsset activeAsset = GetActiveRenderPipelineAsset();
            string typeName = activeAsset != null ? activeAsset.GetType().FullName : string.Empty;
            int majorVersion = ParseUnityMajorVersion(Application.unityVersion);
            return DetectRenderPipeline(typeName, majorVersion);
        }

        /// <summary>
        /// Pure deterministic pipeline classifier suitable for unit tests and offline tooling.
        /// </summary>
        public static VfxRenderPipelineKind DetectRenderPipeline(string pipelineAssetTypeName, int unityMajorVersion)
        {
            if (string.IsNullOrWhiteSpace(pipelineAssetTypeName))
            {
                return VfxRenderPipelineKind.BuiltIn;
            }

            bool isUrp = pipelineAssetTypeName.IndexOf("UniversalRenderPipelineAsset", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         pipelineAssetTypeName.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isUrp)
            {
                return VfxRenderPipelineKind.BuiltIn;
            }

            return unityMajorVersion >= 6000
                ? VfxRenderPipelineKind.Unity6_URP17
                : VfxRenderPipelineKind.Unity2022_URP14;
        }

        /// <summary>
        /// Resolves the canonical shader name for a given <see cref="VfxShaderKind"/> and <see cref="VfxRenderPipelineKind"/>.
        /// </summary>
        public static string ResolveShaderName(VfxShaderKind shaderKind, VfxRenderPipelineKind pipeline)
        {
            switch (pipeline)
            {
                case VfxRenderPipelineKind.Unity6_URP17:
                    switch (shaderKind)
                    {
                        case VfxShaderKind.SixWayLitMV: return ShaderUrp17_6Way;
                        case VfxShaderKind.ArchetypeMeshErosion: return ShaderUrp17_Erosion;
                        case VfxShaderKind.SurfaceImpactDecal: return ShaderUrp17_Decal;
                        case VfxShaderKind.LitDebris: return "Universal Render Pipeline/Lit";
                        case VfxShaderKind.ParticlesUnlit: return "Universal Render Pipeline/Particles/Unlit";
                        default: return ShaderUrp17_Erosion;
                    }

                case VfxRenderPipelineKind.Unity2022_URP14:
                    switch (shaderKind)
                    {
                        case VfxShaderKind.SixWayLitMV: return ShaderUrp14_6Way;
                        case VfxShaderKind.ArchetypeMeshErosion: return ShaderUrp14_Erosion;
                        case VfxShaderKind.SurfaceImpactDecal: return ShaderUrp14_Decal;
                        case VfxShaderKind.LitDebris: return "Universal Render Pipeline/Lit";
                        case VfxShaderKind.ParticlesUnlit: return "Universal Render Pipeline/Particles/Unlit";
                        default: return ShaderUrp14_Erosion;
                    }

                case VfxRenderPipelineKind.BuiltIn:
                default:
                    switch (shaderKind)
                    {
                        case VfxShaderKind.SixWayLitMV: return ShaderBuiltIn_6Way;
                        case VfxShaderKind.ArchetypeMeshErosion: return ShaderBuiltIn_Erosion;
                        case VfxShaderKind.SurfaceImpactDecal: return ShaderBuiltIn_Decal;
                        case VfxShaderKind.LitDebris: return "Standard";
                        case VfxShaderKind.ParticlesUnlit: return "Particles/Standard Unlit";
                        default: return ShaderBuiltIn_Erosion;
                    }
            }
        }

        /// <summary>
        /// Maps any legacy or URP17 shader name string (e.g. "VFXForge/URP17/6WayLitMV") to the equivalent
        /// shader name for the requested target render pipeline.
        /// </summary>
        public static string RemapShaderNameForPipeline(string requestedShaderName, VfxRenderPipelineKind pipeline)
        {
            if (string.IsNullOrWhiteSpace(requestedShaderName))
            {
                return ResolveShaderName(VfxShaderKind.ArchetypeMeshErosion, pipeline);
            }

            if (TryClassifyShaderKind(requestedShaderName, out VfxShaderKind kind))
            {
                return ResolveShaderName(kind, pipeline);
            }

            return requestedShaderName;
        }

        /// <summary>
        /// Classifies a VFX-Forge or standard shader name into a logical <see cref="VfxShaderKind"/>.
        /// </summary>
        public static bool TryClassifyShaderKind(string shaderName, out VfxShaderKind kind)
        {
            kind = VfxShaderKind.ArchetypeMeshErosion;
            if (string.IsNullOrWhiteSpace(shaderName)) return false;

            if (shaderName.IndexOf("6WayLitMV", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VfxShaderKind.SixWayLitMV;
                return true;
            }
            if (shaderName.IndexOf("ArchetypeMeshErosion", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VfxShaderKind.ArchetypeMeshErosion;
                return true;
            }
            if (shaderName.IndexOf("GroundCraterDecal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                shaderName.IndexOf("SurfaceImpactDecal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = VfxShaderKind.SurfaceImpactDecal;
                return true;
            }
            if (string.Equals(shaderName, "Universal Render Pipeline/Lit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(shaderName, "Standard", StringComparison.OrdinalIgnoreCase))
            {
                kind = VfxShaderKind.LitDebris;
                return true;
            }
            if (string.Equals(shaderName, "Universal Render Pipeline/Particles/Unlit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(shaderName, "Particles/Standard Unlit", StringComparison.OrdinalIgnoreCase))
            {
                kind = VfxShaderKind.ParticlesUnlit;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Finds the best available <see cref="Shader"/> for the requested shader name under the active project pipeline,
        /// with ordered multi-pipeline fallbacks to guarantee zero pink InternalErrorShader materials.
        /// </summary>
        public static Shader FindShaderForActivePipeline(string requestedShaderName)
        {
            VfxRenderPipelineKind activePipeline = DetectActiveRenderPipeline();
            string mapped = RemapShaderNameForPipeline(requestedShaderName, activePipeline);

            Shader shader = Shader.Find(mapped);
            if (shader != null) return shader;

            if (!string.Equals(mapped, requestedShaderName, StringComparison.Ordinal))
            {
                shader = Shader.Find(requestedShaderName);
                if (shader != null) return shader;
            }

            if (TryClassifyShaderKind(requestedShaderName, out VfxShaderKind kind))
            {
                // Cross-pipeline fallback cascade
                shader = Shader.Find(ResolveShaderName(kind, VfxRenderPipelineKind.Unity6_URP17))
                         ?? Shader.Find(ResolveShaderName(kind, VfxRenderPipelineKind.Unity2022_URP14))
                         ?? Shader.Find(ResolveShaderName(kind, VfxRenderPipelineKind.BuiltIn));
                if (shader != null) return shader;
            }

            if (activePipeline == VfxRenderPipelineKind.BuiltIn)
            {
                return Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Standard")
                       ?? Shader.Find("Sprites/Default");
            }

            return Shader.Find("Universal Render Pipeline/Particles/Unlit")
                   ?? Shader.Find("Universal Render Pipeline/Unlit")
                   ?? Shader.Find("Sprites/Default");
        }

        // =========================================================================
        // UNITY MENU ENTRY & BATCH MATERIALIZATION
        // =========================================================================

        [MenuItem("Tools/VFX-Forge/Materialize Imported JSON Recipes")]
        public static void MaterializeImportedRecipesMenu()
        {
            VfxMaterializeSummary summary = MaterializeImportedRecipes();
            Debug.Log(
                $"[VfxAutoMaterializer] Pipeline={summary.detectedPipeline} | Found={summary.totalJsonFound} | " +
                $"Succeeded={summary.succeededCount} | Skipped={summary.skippedCount} | Failed={summary.failedCount}");
        }

        /// <summary>
        /// Scans <c>Assets/**/VFXForge/**/Recipes/*.json</c> (or <paramref name="customRootDirectory"/>) and compiles
        /// every valid JSON recipe into native Materials, StyleProfiles, RecipeAssets, and Prefabs matching the active pipeline.
        /// </summary>
        public static VfxMaterializeSummary MaterializeImportedRecipes(
            string customRootDirectory = null,
            VfxRenderPipelineKind? pipelineOverride = null,
            bool skipInvalidFixtures = true)
        {
            VfxRenderPipelineKind? prevOverride = _pipelineOverrideForSession;
            if (pipelineOverride.HasValue)
            {
                _pipelineOverrideForSession = pipelineOverride.Value;
            }

            try
            {
                VfxRenderPipelineKind pipeline = DetectActiveRenderPipeline();
                string searchRoot = string.IsNullOrWhiteSpace(customRootDirectory)
                    ? Application.dataPath
                    : customRootDirectory;

                var summary = new VfxMaterializeSummary
                {
                    detectedPipeline = pipeline,
                    searchRoot = searchRoot
                };

                List<string> recipeFiles = DiscoverRecipeJsonFiles(searchRoot, customRootDirectory != null);
                summary.totalJsonFound = recipeFiles.Count;

                for (int i = 0; i < recipeFiles.Count; i++)
                {
                    string jsonPath = recipeFiles[i];
                    string fileName = Path.GetFileName(jsonPath) ?? string.Empty;

                    if (skipInvalidFixtures && fileName.StartsWith("invalid_", StringComparison.OrdinalIgnoreCase))
                    {
                        summary.skippedCount++;
                        summary.skippedPaths.Add(jsonPath);
                        continue;
                    }

                    VfxCompileResult compileResult = VfxRecipeJsonCompiler.CompileRecipeFromJson(
                        jsonPath,
                        runVerify: false,
                        runCapture: false,
                        captureOutputDir: null,
                        persistAssets: true);

                    summary.results.Add(compileResult);
                    if (compileResult.passed)
                    {
                        summary.succeededCount++;
                    }
                    else
                    {
                        summary.failedCount++;
                        Debug.LogWarning($"[VfxAutoMaterializer] Failed to materialize '{jsonPath}' ({compileResult.issues.Count} issues).");
                    }
                }

                if (summary.succeededCount > 0)
                {
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }

                return summary;
            }
            finally
            {
                _pipelineOverrideForSession = prevOverride;
            }
        }

        /// <summary>
        /// Discovers JSON recipe files under <c>Assets/**/VFXForge/**/Recipes/*.json</c> (or all <c>*.json</c> in a custom directory).
        /// </summary>
        public static List<string> DiscoverRecipeJsonFiles(string rootDirectory, bool acceptDirectJsonFiles = false)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
            {
                return found;
            }

            string[] allJson = Directory.GetFiles(rootDirectory, "*.json", SearchOption.AllDirectories);
            for (int i = 0; i < allJson.Length; i++)
            {
                string fullPath = allJson[i];
                string normalized = fullPath.Replace('\\', '/');
                if (acceptDirectJsonFiles)
                {
                    found.Add(fullPath);
                    continue;
                }

                bool insideVfxForge = normalized.IndexOf("/VFXForge/", StringComparison.OrdinalIgnoreCase) >= 0;
                bool insideRecipes = normalized.IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) >= 0;
                if (insideVfxForge && insideRecipes)
                {
                    found.Add(fullPath);
                }
            }

            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        private static RenderPipelineAsset GetActiveRenderPipelineAsset()
        {
#if UNITY_6000_0_OR_NEWER
            return GraphicsSettings.defaultRenderPipeline != null
                ? GraphicsSettings.defaultRenderPipeline
                : QualitySettings.renderPipeline;
#else
            return GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline
                : QualitySettings.renderPipeline;
#endif
        }

        internal static int ParseUnityMajorVersion(string unityVersion)
        {
            if (string.IsNullOrWhiteSpace(unityVersion)) return 6000;
            int dot = unityVersion.IndexOf('.');
            string head = dot > 0 ? unityVersion.Substring(0, dot) : unityVersion;
            return int.TryParse(head, out int major) ? major : 6000;
        }
    }
}
