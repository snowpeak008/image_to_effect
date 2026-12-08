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
        public string outputRootAssetPath;
        public int totalJsonFound;
        public int succeededCount;
        public int skippedCount;
        public int failedCount;
        public List<string> discoveredAssetPaths = new List<string>();
        public List<string> missingPoolAssets = new List<string>();
        public List<VfxCompileResult> results = new List<VfxCompileResult>();
        public List<string> skippedPaths = new List<string>();
    }

    /// <summary>
    /// Out-of-the-box Unity v2.0.1 Auto-Materializer for pure-JSON / UPM / unitypackage workflows.
    /// Automatically detects whether the host Unity project runs Unity 6 URP 17, Unity 2022 LTS URP 14,
    /// or Built-in Render Pipeline, scans both Packages/ and Assets/ recipe directories, remaps shaders seamlessly,
    /// and materializes imported JSON recipes into writable <c>Assets/VFXForge/Materialized/&lt;recipeId&gt;/</c>.
    /// </summary>
    public static class VfxAutoMaterializer
    {
        public const string MaterializedOutputRoot = "Assets/VFXForge/Materialized";
        public const string DefaultPackageName = "com.vfxforge.core";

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
            LogStructuredSummary("Menu", summary);
        }

        /// <summary>
        /// Zero-argument static batchmode entry point for CLI / CI automation (<c>-executeMethod</c>).
        /// Scans both <c>Packages/</c> and <c>Assets/</c> recipe directories, writes materialized assets strictly
        /// under writable <c>Assets/VFXForge/Materialized/&lt;recipeId&gt;/</c>, emits structured statistics,
        /// and treats any missing texture/mesh pool asset as a hard error rather than emitting silent empty materials.
        /// </summary>
        public static void MaterializeAllImportedRecipesBatch()
        {
            VfxMaterializeSummary summary = MaterializeImportedRecipes(
                customRootDirectory: null,
                pipelineOverride: null,
                skipInvalidFixtures: true,
                outputRootAssetPath: MaterializedOutputRoot,
                failOnMissingPoolAssets: true);

            LogStructuredSummary("Batch", summary);

            bool hasMissingAssets = summary.missingPoolAssets != null && summary.missingPoolAssets.Count > 0;
            if (summary.failedCount > 0 || hasMissingAssets)
            {
                Debug.LogError(
                    $"[VfxAutoMaterializer][Batch] FAILED: failedCount={summary.failedCount}, " +
                    $"missingPoolAssets={summary.missingPoolAssets.Count}. See preceding error logs for details.");

                if (Application.isBatchMode && !IsRunningUnitTests())
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>
        /// Scans UPM <c>Packages/com.vfxforge.core/**/Recipes/*.json</c>, <c>Packages/**/VFXForge/**/Recipes/*.json</c>,
        /// <c>Packages/**/Samples~/**/Recipes/*.json</c>, and <c>Assets/**/VFXForge/**/Recipes/*.json</c>
        /// (or <paramref name="customRootDirectory"/>) and compiles every valid JSON recipe into native Materials,
        /// StyleProfiles, RecipeAssets, and Prefabs under writable <c>Assets/VFXForge/Materialized/&lt;recipeId&gt;/</c>.
        /// </summary>
        public static VfxMaterializeSummary MaterializeImportedRecipes(
            string customRootDirectory = null,
            VfxRenderPipelineKind? pipelineOverride = null,
            bool skipInvalidFixtures = true,
            string outputRootAssetPath = MaterializedOutputRoot,
            bool failOnMissingPoolAssets = true)
        {
            VfxRenderPipelineKind? prevOverride = _pipelineOverrideForSession;
            if (pipelineOverride.HasValue)
            {
                _pipelineOverrideForSession = pipelineOverride.Value;
            }

            try
            {
                VfxRenderPipelineKind pipeline = DetectActiveRenderPipeline();
                string safeOutputRoot = ResolveWritableOutputRoot(outputRootAssetPath);
                string searchRoot = string.IsNullOrWhiteSpace(customRootDirectory)
                    ? "Packages/ + Assets/"
                    : customRootDirectory;

                var summary = new VfxMaterializeSummary
                {
                    detectedPipeline = pipeline,
                    searchRoot = searchRoot,
                    outputRootAssetPath = safeOutputRoot
                };

                List<string> recipeEntries = string.IsNullOrWhiteSpace(customRootDirectory)
                    ? DiscoverRecipeJsonAssetPaths()
                    : DiscoverRecipeJsonFiles(customRootDirectory, acceptDirectJsonFiles: true);

                summary.discoveredAssetPaths.AddRange(recipeEntries);
                summary.totalJsonFound = recipeEntries.Count;

                var missingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < recipeEntries.Count; i++)
                {
                    string entryPath = recipeEntries[i];
                    string diskPath = ResolveRecipeDiskPath(entryPath);
                    string fileName = Path.GetFileName(entryPath) ?? string.Empty;

                    if (skipInvalidFixtures && fileName.StartsWith("invalid_", StringComparison.OrdinalIgnoreCase))
                    {
                        summary.skippedCount++;
                        summary.skippedPaths.Add(entryPath);
                        continue;
                    }

                    VfxCompileResult compileResult = VfxRecipeJsonCompiler.CompileRecipeFromJson(
                        diskPath,
                        runVerify: false,
                        runCapture: false,
                        captureOutputDir: null,
                        persistAssets: true,
                        outputRootAssetPath: safeOutputRoot,
                        failOnMissingPoolAssets: failOnMissingPoolAssets);

                    if (compileResult.missingPoolAssets != null)
                    {
                        for (int m = 0; m < compileResult.missingPoolAssets.Count; m++)
                        {
                            string missing = compileResult.missingPoolAssets[m];
                            if (missingSet.Add(missing))
                            {
                                summary.missingPoolAssets.Add(missing);
                            }
                        }
                    }

                    summary.results.Add(compileResult);
                    if (compileResult.passed)
                    {
                        summary.succeededCount++;
                    }
                    else
                    {
                        summary.failedCount++;
                        Debug.LogError(
                            $"[VfxAutoMaterializer] Failed to materialize '{entryPath}' (disk='{diskPath}', " +
                            $"issues={compileResult.issues.Count}, missingPoolAssets={compileResult.missingPoolAssets.Count}).");
                        for (int idx = 0; idx < compileResult.issues.Count; idx++)
                        {
                            VfxCompileIssue issue = compileResult.issues[idx];
                            if (string.Equals(issue.severity, "Error", StringComparison.OrdinalIgnoreCase))
                            {
                                Debug.LogError($"  [{issue.code}] ({issue.field}): {issue.message}");
                            }
                        }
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
        /// Discovers JSON recipe asset paths across both UPM Packages and project Assets:
        /// 1) <c>Packages/com.vfxforge.core/**/Recipes/*.json</c> (including installed package resolvedPath &amp; Samples~);
        /// 2) <c>Packages/**/VFXForge/**/Recipes/*.json</c> and <c>Packages/**/Samples~/**/Recipes/*.json</c>;
        /// 3) <c>Assets/**/VFXForge/**/Recipes/*.json</c>.
        /// </summary>
        public static List<string> DiscoverRecipeJsonAssetPaths()
        {
            string projectRoot = !string.IsNullOrWhiteSpace(Application.dataPath)
                ? Directory.GetParent(Application.dataPath)?.FullName
                : null;
            return DiscoverRecipeJsonAssetPaths(projectRoot, includeInstalledPackageInfo: true);
        }

        /// <summary>
        /// Testable overload that discovers recipe JSON paths under the given Unity project root
        /// (<c>Packages/</c> and <c>Assets/</c>) with optional UPM <c>PackageInfo</c> resolution.
        /// </summary>
        internal static List<string> DiscoverRecipeJsonAssetPaths(string projectRoot, bool includeInstalledPackageInfo)
        {
            var results = new List<string>();
            var seenFullDiskPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Installed UPM package (covers embedded, local file:, git, and PackageCache installs)
            if (includeInstalledPackageInfo)
            {
                var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(VfxAutoMaterializer).Assembly);
                if (pkgInfo != null && !string.IsNullOrWhiteSpace(pkgInfo.resolvedPath) && Directory.Exists(pkgInfo.resolvedPath))
                {
                    string pkgAssetPrefix = string.IsNullOrWhiteSpace(pkgInfo.assetPath)
                        ? $"Packages/{DefaultPackageName}"
                        : pkgInfo.assetPath.Replace('\\', '/').TrimEnd('/');
                    ScanPackageDirectoryForRecipes(pkgInfo.resolvedPath, pkgAssetPrefix, isCoreVfxPackage: true, seenFullDiskPaths, results);
                }
            }

            if (!string.IsNullOrWhiteSpace(projectRoot) && Directory.Exists(projectRoot))
            {
                // 2. Project Packages/ directory (Packages/com.vfxforge.core/**, Packages/**/VFXForge/**, Packages/**/Samples~/**)
                string packagesRoot = Path.Combine(projectRoot, "Packages");
                if (Directory.Exists(packagesRoot))
                {
                    ScanProjectPackagesRoot(packagesRoot, seenFullDiskPaths, results);
                }

                // 3. Project Assets/**/VFXForge/**/Recipes/*.json
                string assetsRoot = Path.Combine(projectRoot, "Assets");
                if (Directory.Exists(assetsRoot))
                {
                    string[] assetJsons = Directory.GetFiles(assetsRoot, "*.json", SearchOption.AllDirectories);
                    string assetsRootNorm = Path.GetFullPath(assetsRoot).Replace('\\', '/').TrimEnd('/');
                    for (int i = 0; i < assetJsons.Length; i++)
                    {
                        string fullPath = Path.GetFullPath(assetJsons[i]);
                        string fullNorm = fullPath.Replace('\\', '/');
                        if (!fullNorm.StartsWith(assetsRootNorm + "/", StringComparison.OrdinalIgnoreCase)) continue;

                        string relInsideAssets = fullNorm.Substring(assetsRootNorm.Length + 1);
                        string logicalPath = "Assets/" + relInsideAssets;
                        if (IsMatchingAssetRecipePath(logicalPath) && seenFullDiskPaths.Add(fullPath))
                        {
                            results.Add(logicalPath);
                        }
                    }
                }
            }

            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        /// <summary>
        /// Discovers JSON recipe files under a given root directory.
        /// Matches <c>**/com.vfxforge.core/**/Recipes/*.json</c>, <c>**/VFXForge/**/Recipes/*.json</c>,
        /// <c>**/Samples~/**/Recipes/*.json</c>, or all <c>*.json</c> when <paramref name="acceptDirectJsonFiles"/> is true.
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

                bool insideRecipes = normalized.IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!insideRecipes) continue;

                bool insideVfxForge = normalized.IndexOf("/VFXForge/", StringComparison.OrdinalIgnoreCase) >= 0;
                bool insideCorePkg = normalized.IndexOf($"/{DefaultPackageName}/", StringComparison.OrdinalIgnoreCase) >= 0;
                bool insideSamples = normalized.IndexOf("/Samples~/", StringComparison.OrdinalIgnoreCase) >= 0;
                if (insideVfxForge || insideCorePkg || insideSamples)
                {
                    found.Add(fullPath);
                }
            }

            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found;
        }

        private static void ScanProjectPackagesRoot(
            string packagesRoot,
            HashSet<string> seenFullDiskPaths,
            List<string> results)
        {
            string[] allJson = Directory.GetFiles(packagesRoot, "*.json", SearchOption.AllDirectories);
            string packagesRootNorm = Path.GetFullPath(packagesRoot).Replace('\\', '/').TrimEnd('/');

            for (int i = 0; i < allJson.Length; i++)
            {
                string fullPath = Path.GetFullPath(allJson[i]);
                string fullNorm = fullPath.Replace('\\', '/');
                if (!fullNorm.StartsWith(packagesRootNorm + "/", StringComparison.OrdinalIgnoreCase)) continue;

                string relInsidePackages = fullNorm.Substring(packagesRootNorm.Length + 1);
                string logicalPath = "Packages/" + relInsidePackages;
                if (IsMatchingPackageRecipePath(logicalPath) && seenFullDiskPaths.Add(fullPath))
                {
                    results.Add(logicalPath);
                }
            }
        }

        private static void ScanPackageDirectoryForRecipes(
            string packageDiskRoot,
            string packageAssetPrefix,
            bool isCoreVfxPackage,
            HashSet<string> seenFullDiskPaths,
            List<string> results)
        {
            string[] allJson = Directory.GetFiles(packageDiskRoot, "*.json", SearchOption.AllDirectories);
            string diskRootNorm = Path.GetFullPath(packageDiskRoot).Replace('\\', '/').TrimEnd('/');

            for (int i = 0; i < allJson.Length; i++)
            {
                string fullPath = Path.GetFullPath(allJson[i]);
                string fullNorm = fullPath.Replace('\\', '/');
                if (!fullNorm.StartsWith(diskRootNorm + "/", StringComparison.OrdinalIgnoreCase)) continue;

                string relInsidePkg = fullNorm.Substring(diskRootNorm.Length + 1);
                string logicalPath = packageAssetPrefix + "/" + relInsidePkg;

                bool insideRecipes = logicalPath.IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!insideRecipes) continue;

                if ((isCoreVfxPackage || IsMatchingPackageRecipePath(logicalPath)) && seenFullDiskPaths.Add(fullPath))
                {
                    results.Add(logicalPath);
                }
            }
        }

        public static bool IsMatchingPackageRecipePath(string normalizedPath)
        {
            if (string.IsNullOrWhiteSpace(normalizedPath)) return false;
            string p = normalizedPath.Replace('\\', '/');
            if (!p.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)) return false;
            if (!p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return false;
            if (p.IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) < 0) return false;

            return p.StartsWith($"Packages/{DefaultPackageName}/", StringComparison.OrdinalIgnoreCase) ||
                   p.IndexOf("/VFXForge/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.IndexOf("/Samples~/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsMatchingAssetRecipePath(string normalizedPath)
        {
            if (string.IsNullOrWhiteSpace(normalizedPath)) return false;
            string p = normalizedPath.Replace('\\', '/');
            if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) return false;
            if (!p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return false;
            return p.IndexOf("/VFXForge/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   p.IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string ResolveWritableOutputRoot(string requestedOutputRoot)
        {
            if (string.IsNullOrWhiteSpace(requestedOutputRoot))
            {
                return MaterializedOutputRoot;
            }

            string normalized = requestedOutputRoot.Replace('\\', '/').Trim().TrimEnd('/');
            if (normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "Assets", StringComparison.OrdinalIgnoreCase))
            {
                return normalized;
            }

            Debug.LogWarning(
                $"[VfxAutoMaterializer] Refusing to write materialized assets into non-writable path '{requestedOutputRoot}'. " +
                $"Redirecting to writable '{MaterializedOutputRoot}'.");
            return MaterializedOutputRoot;
        }

        internal static string ResolveRecipeDiskPath(string assetOrDiskPath, string projectRootOverride = null)
        {
            if (string.IsNullOrWhiteSpace(assetOrDiskPath)) return assetOrDiskPath;
            if (File.Exists(assetOrDiskPath)) return assetOrDiskPath;

            string normalized = assetOrDiskPath.Replace('\\', '/');
            string projectRoot = !string.IsNullOrWhiteSpace(projectRootOverride)
                ? projectRootOverride
                : (!string.IsNullOrWhiteSpace(Application.dataPath) ? Directory.GetParent(Application.dataPath)?.FullName : null);

            if (normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                // First ask UPM PackageInfo (handles PackageCache / file: / git packages outside projectRoot/Packages)
                var pkgByAsset = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(normalized);
                if (pkgByAsset != null && !string.IsNullOrWhiteSpace(pkgByAsset.resolvedPath) && !string.IsNullOrWhiteSpace(pkgByAsset.assetPath))
                {
                    string prefix = pkgByAsset.assetPath.Replace('\\', '/').TrimEnd('/') + "/";
                    if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string rel = normalized.Substring(prefix.Length).Replace('/', Path.DirectorySeparatorChar);
                        string candidate = Path.Combine(pkgByAsset.resolvedPath, rel);
                        if (File.Exists(candidate)) return candidate;
                    }
                }

                // Also check assembly package info (for Samples~ paths hidden from FindForAssetPath)
                var asmPkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(VfxAutoMaterializer).Assembly);
                if (asmPkg != null && !string.IsNullOrWhiteSpace(asmPkg.resolvedPath) && !string.IsNullOrWhiteSpace(asmPkg.assetPath))
                {
                    string prefix = asmPkg.assetPath.Replace('\\', '/').TrimEnd('/') + "/";
                    if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string rel = normalized.Substring(prefix.Length).Replace('/', Path.DirectorySeparatorChar);
                        string candidate = Path.Combine(asmPkg.resolvedPath, rel);
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(projectRoot))
            {
                string combined = Path.Combine(projectRoot, normalized.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(combined)) return combined;
            }

            return assetOrDiskPath;
        }

        private static void LogStructuredSummary(string mode, VfxMaterializeSummary summary)
        {
            Debug.Log(
                $"[VfxAutoMaterializer][{mode}] Pipeline={summary.detectedPipeline} | OutputRoot={summary.outputRootAssetPath} | " +
                $"Found={summary.totalJsonFound} | Succeeded={summary.succeededCount} | Skipped={summary.skippedCount} | " +
                $"Failed={summary.failedCount} | MissingPoolAssets={summary.missingPoolAssets.Count}");
            Debug.Log($"[VfxAutoMaterializer][{mode}][JSON] {JsonUtility.ToJson(summary, prettyPrint: false)}");
        }

        private static bool IsRunningUnitTests()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-runTests", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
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
