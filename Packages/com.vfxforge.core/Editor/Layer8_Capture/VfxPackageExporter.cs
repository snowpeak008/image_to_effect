using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Editor.Layer2;

namespace VFXForge.Editor.Layer8
{
    /// <summary>
    /// Milestone M2 Commercial Delivery Package Exporter.
    /// Exports selected VFX-Forge recipes/prefabs with minimal exact dependency closure into either:
    /// - "unitypackage": standalone .unitypackage via AssetDatabase.ExportPackage(IncludeDependencies)
    /// - "upm": self-contained Unity Package Manager directory (package.json + Runtime/ + Shaders/ + Schemas/ + Samples~/ + THIRD_PARTY_NOTICES.md)
    /// Enforces zero Tier-B / Unlicensed / legacy path / test-video leakage and emits a SHA256-verified manifest JSON.
    /// </summary>
    public static class VfxPackageExporter
    {
        private static readonly string[] ForbiddenFragments =
        {
            "unlicensed",
            "tierb",
            "tier_b",
            "opensourcevfxlibrary",
            "/reports/",
            "\\reports\\",
            "image_to_smart/assets",
            "b_tier"
        };

        private static readonly string[] ForbiddenExtensions =
        {
            ".mp4",
            ".mov",
            ".avi",
            ".mkv",
            ".vdb",
            ".blend",
            ".log"
        };

        [MenuItem("VFX-Forge/M2/Export All Recipes (UnityPackage)")]
        public static void ExportAllUnityPackageMenu()
        {
            string outDir = Path.Combine(GetForgeRoot(), "Dist");
            ExportPackage("all", "unitypackage", outDir);
        }

        [MenuItem("VFX-Forge/M2/Export All Recipes (Standalone UPM)")]
        public static void ExportAllUpmMenu()
        {
            string outDir = Path.Combine(GetForgeRoot(), "Dist");
            ExportPackage("all", "upm", outDir);
        }

        public static void ExportPackageBatch()
        {
            string recipesArg = GetArgValue("-vfxExportRecipes");
            string formatArg = GetArgValue("-vfxExportFormat");
            string outDirArg = GetArgValue("-vfxExportOut");

            if (string.IsNullOrWhiteSpace(recipesArg)) recipesArg = "all";
            if (string.IsNullOrWhiteSpace(formatArg)) formatArg = "upm";
            if (string.IsNullOrWhiteSpace(outDirArg)) outDirArg = Path.Combine(GetForgeRoot(), "Dist");

            bool ok = ExportPackage(recipesArg, formatArg, outDirArg);
            if (!ok)
            {
                Debug.LogError("[VfxPackageExporter] Export FAILED.");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[VfxPackageExporter] Export SUCCEEDED (format={formatArg}, recipes={recipesArg}, out={outDirArg}).");
        }

        public static bool ExportPackage(string recipesSelector, string format, string outputDir)
        {
            format = (format ?? "upm").Trim().ToLowerInvariant();
            if (format != "unitypackage" && format != "upm")
            {
                Debug.LogError($"[VfxPackageExporter] Unsupported format '{format}'. Expected 'unitypackage' or 'upm'.");
                return false;
            }

            Directory.CreateDirectory(outputDir);
            string forgeRoot = GetForgeRoot();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;

            // 1. Resolve requested recipes and root asset paths
            var selectedRecipeIds = new List<string>();
            var rootAssetPaths = ResolveSelectedAssetPaths(recipesSelector, selectedRecipeIds);
            if (rootAssetPaths.Count == 0)
            {
                Debug.LogError($"[VfxPackageExporter] No matching recipes/prefabs found for selector '{recipesSelector}'.");
                return false;
            }

            // 2. Sync docs into Assets/VFXForge/Docs/ so unitypackage includes PROGRAMMER_API_GUIDE.md cleanly
            var syncedDocsAssets = SyncDocsIntoAssets(forgeRoot);

            // 3. Collect exact minimal dependency closure via AssetDatabase.GetDependencies
            var depClosure = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] rawDeps = AssetDatabase.GetDependencies(rootAssetPaths.ToArray(), true);
            foreach (var dep in rawDeps)
            {
                if (string.IsNullOrWhiteSpace(dep)) continue;
                string norm = dep.Replace('\\', '/');
                if (norm.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    depClosure.Add(norm);
                }
            }
            foreach (var rp in rootAssetPaths) depClosure.Add(rp.Replace('\\', '/'));

            // Always include THIRD_PARTY_NOTICES.md + synced docs
            const string noticesAsset = "Assets/ThirdParty_MIT/THIRD_PARTY_NOTICES.md";
            if (File.Exists(Path.Combine(projectRoot, noticesAsset)))
            {
                depClosure.Add(noticesAsset);
            }
            foreach (var docAsset in syncedDocsAssets)
            {
                depClosure.Add(docAsset);
            }

            // 4. Strict zero-leak audit on dependency closure
            var leakViolations = new List<string>();
            var auditedAssets = new List<string>();
            foreach (var assetPath in depClosure)
            {
                if (IsForbiddenPath(assetPath, out string reason))
                {
                    leakViolations.Add($"{assetPath}: {reason}");
                    continue;
                }
                string absPath = Path.Combine(projectRoot, assetPath);
                if (File.Exists(absPath))
                {
                    auditedAssets.Add(assetPath);
                }
            }
            auditedAssets.Sort(StringComparer.OrdinalIgnoreCase);

            if (leakViolations.Count > 0)
            {
                Debug.LogError($"[VfxPackageExporter] HARD REJECT: {leakViolations.Count} forbidden/Tier-B leakage path(s) detected!");
                foreach (var v in leakViolations) Debug.LogError($"  LEAK: {v}");
                return false;
            }

            string tag = string.Equals(recipesSelector, "all", StringComparison.OrdinalIgnoreCase)
                ? "all"
                : SanitizeFileName(string.Join("_", selectedRecipeIds));
            if (tag.Length > 48) tag = tag.Substring(0, 48);

            if (format == "unitypackage")
            {
                return ExportUnityPackage(outputDir, tag, selectedRecipeIds, auditedAssets);
            }
            else
            {
                return ExportStandaloneUpm(forgeRoot, projectRoot, outputDir, selectedRecipeIds, auditedAssets);
            }
        }

        private static bool ExportUnityPackage(
            string outputDir,
            string tag,
            List<string> selectedRecipeIds,
            List<string> auditedAssets)
        {
            string pkgFileName = $"vfxforge_{tag}.unitypackage";
            string pkgOutPath = Path.Combine(outputDir, pkgFileName);
            if (File.Exists(pkgOutPath)) File.Delete(pkgOutPath);

            AssetDatabase.ExportPackage(
                auditedAssets.ToArray(),
                pkgOutPath,
                ExportPackageOptions.IncludeDependencies);

            if (!File.Exists(pkgOutPath))
            {
                Debug.LogError($"[VfxPackageExporter] Unity failed to write '{pkgOutPath}'.");
                return false;
            }

            long byteSize = new FileInfo(pkgOutPath).Length;
            string sha256 = ComputeFileSha256(pkgOutPath);

            var manifest = new Dictionary<string, object>
            {
                ["format"] = "unitypackage",
                ["timestampUtc"] = DateTime.UtcNow.ToString("O"),
                ["unityVersion"] = Application.unityVersion,
                ["outputPath"] = pkgOutPath,
                ["fileName"] = pkgFileName,
                ["fileCount"] = auditedAssets.Count,
                ["totalBytes"] = byteSize,
                ["totalSizeMB"] = Math.Round(byteSize / (1024.0 * 1024.0), 3),
                ["sha256"] = sha256,
                ["recipesIncluded"] = ToObjList(selectedRecipeIds),
                ["audit"] = new Dictionary<string, object>
                {
                    ["tierBLeakCount"] = 0,
                    ["legacyPathLeakCount"] = 0,
                    ["testVideoLeakCount"] = 0,
                    ["passed"] = true
                },
                ["includedAssets"] = ToObjList(auditedAssets)
            };

            string manifestPath = Path.Combine(outputDir, $"export_manifest_unitypackage_{tag}.json");
            File.WriteAllText(manifestPath, VfxMiniJson.Serialize(manifest, true), new UTF8Encoding(false));
            Debug.Log($"[VfxPackageExporter] Wrote {pkgOutPath} ({byteSize} bytes, {auditedAssets.Count} assets, SHA256={sha256})");
            return true;
        }

        private static bool ExportStandaloneUpm(
            string forgeRoot,
            string projectRoot,
            string outputDir,
            List<string> selectedRecipeIds,
            List<string> auditedAssets)
        {
            string upmDir = Path.Combine(outputDir, "com.vfxforge.core");
            if (Directory.Exists(upmDir))
            {
                Directory.Delete(upmDir, true);
            }
            Directory.CreateDirectory(upmDir);

            string srcPkgRoot = Path.Combine(forgeRoot, "Packages", "com.vfxforge.core");

            // 1. Write standalone package.json with Samples~ descriptor
            WriteStandalonePackageJson(srcPkgRoot, Path.Combine(upmDir, "package.json"));

            // 2. Copy README.md, THIRD_PARTY_NOTICES.md, Documentation~
            CopyFileIfExists(Path.Combine(srcPkgRoot, "README.md"), Path.Combine(upmDir, "README.md"));
            CopyFileIfExists(
                Path.Combine(projectRoot, "Assets", "ThirdParty_MIT", "THIRD_PARTY_NOTICES.md"),
                Path.Combine(upmDir, "THIRD_PARTY_NOTICES.md"));

            string docOutDir = Path.Combine(upmDir, "Documentation~");
            Directory.CreateDirectory(docOutDir);
            CopyFileIfExists(Path.Combine(forgeRoot, "docs", "PROGRAMMER_API_GUIDE.md"), Path.Combine(docOutDir, "PROGRAMMER_API_GUIDE.md"));
            CopyFileIfExists(Path.Combine(forgeRoot, "docs", "AI_AGENT_INTEGRATION.md"), Path.Combine(docOutDir, "AI_AGENT_INTEGRATION.md"));

            // 3. Copy Runtime/ and Shaders/ (including .meta files so GUID references stay intact!)
            CopyDirectoryFiltered(Path.Combine(srcPkgRoot, "Runtime"), Path.Combine(upmDir, "Runtime"));
            CopyDirectoryFiltered(Path.Combine(srcPkgRoot, "Shaders"), Path.Combine(upmDir, "Shaders"));
            CopyFileIfExists(Path.Combine(srcPkgRoot, "Runtime.meta"), Path.Combine(upmDir, "Runtime.meta"));
            CopyFileIfExists(Path.Combine(srcPkgRoot, "Shaders.meta"), Path.Combine(upmDir, "Shaders.meta"));

            // 4. Copy Schemas/ (Draft 2020-12 JSON Schemas + vfx_catalog_index.json)
            string srcSchemas = Path.Combine(forgeRoot, "Schemas");
            if (Directory.Exists(srcSchemas))
            {
                CopyDirectoryFiltered(srcSchemas, Path.Combine(upmDir, "Schemas"));
            }

            // 5. Copy minimal exact dependency closure into Samples~/StarterVFX/ (with .meta files)
            string sampleRoot = Path.Combine(upmDir, "Samples~", "StarterVFX");
            Directory.CreateDirectory(sampleRoot);

            foreach (var assetPath in auditedAssets)
            {
                // Skip docs already placed in Documentation~/ or THIRD_PARTY_NOTICES.md at root
                if (assetPath.StartsWith("Assets/VFXForge/Docs/", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(assetPath, "Assets/ThirdParty_MIT/THIRD_PARTY_NOTICES.md", StringComparison.OrdinalIgnoreCase)) continue;

                string relUnderAssets = assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    ? assetPath.Substring("Assets/".Length)
                    : assetPath;
                string srcAbs = Path.Combine(projectRoot, assetPath);
                string dstAbs = Path.Combine(sampleRoot, relUnderAssets.Replace('/', Path.DirectorySeparatorChar));
                CopyFileIfExists(srcAbs, dstAbs);
                CopyFileIfExists(srcAbs + ".meta", dstAbs + ".meta");
            }

            // 6. Strict post-export audit of every exported file in com.vfxforge.core/
            var allExportedFiles = Directory.GetFiles(upmDir, "*", SearchOption.AllDirectories);
            Array.Sort(allExportedFiles, StringComparer.OrdinalIgnoreCase);

            int leakCount = 0;
            int videoLeakCount = 0;
            long totalBytes = 0;
            var relFileList = new List<object>(allExportedFiles.Length);

            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < allExportedFiles.Length; i++)
                {
                    string f = allExportedFiles[i];
                    string rel = f.Substring(upmDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (IsForbiddenPath(rel, out string reason))
                    {
                        if (rel.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) videoLeakCount++;
                        else leakCount++;
                        Debug.LogError($"[VfxPackageExporter] UPM post-audit leak: {rel} ({reason})");
                    }

                    long sz = new FileInfo(f).Length;
                    totalBytes += sz;
                    relFileList.Add(rel);

                    byte[] pathBytes = Encoding.UTF8.GetBytes(rel + "\n");
                    sha.TransformBlock(pathBytes, 0, pathBytes.Length, null, 0);
                    byte[] contentBytes = File.ReadAllBytes(f);
                    sha.TransformBlock(contentBytes, 0, contentBytes.Length, null, 0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                string bundleSha256 = BytesToHex(sha.Hash);

                bool auditPassed = leakCount == 0 && videoLeakCount == 0;
                var manifest = new Dictionary<string, object>
                {
                    ["format"] = "upm",
                    ["timestampUtc"] = DateTime.UtcNow.ToString("O"),
                    ["unityVersion"] = Application.unityVersion,
                    ["outputPath"] = upmDir,
                    ["packageName"] = "com.vfxforge.core",
                    ["fileCount"] = allExportedFiles.Length,
                    ["totalBytes"] = totalBytes,
                    ["totalSizeMB"] = Math.Round(totalBytes / (1024.0 * 1024.0), 3),
                    ["sha256"] = bundleSha256,
                    ["recipesIncluded"] = ToObjList(selectedRecipeIds),
                    ["audit"] = new Dictionary<string, object>
                    {
                        ["tierBLeakCount"] = leakCount,
                        ["legacyPathLeakCount"] = 0,
                        ["testVideoLeakCount"] = videoLeakCount,
                        ["passed"] = auditPassed
                    },
                    ["files"] = relFileList
                };

                string manifestPath = Path.Combine(outputDir, "export_manifest_upm.json");
                File.WriteAllText(manifestPath, VfxMiniJson.Serialize(manifest, true), new UTF8Encoding(false));
                Debug.Log($"[VfxPackageExporter] Wrote standalone UPM to {upmDir} ({allExportedFiles.Length} files, {totalBytes} bytes, SHA256={bundleSha256})");
                return auditPassed;
            }
        }

        private static List<string> ResolveSelectedAssetPaths(string recipesSelector, List<string> matchedIds)
        {
            bool selectAll = string.IsNullOrWhiteSpace(recipesSelector) ||
                             string.Equals(recipesSelector.Trim(), "all", StringComparison.OrdinalIgnoreCase);

            var wantedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!selectAll)
            {
                foreach (var part in recipesSelector.Split(','))
                {
                    string trimmed = part.Trim();
                    if (!string.IsNullOrEmpty(trimmed)) wantedIds.Add(trimmed);
                }
            }

            var rootPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Scan all VfxRecipeAssets under Assets/VFXForge
            var recipeGuids = AssetDatabase.FindAssets("t:VfxRecipeAsset", new[] { "Assets/VFXForge" });
            for (int i = 0; i < recipeGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(recipeGuids[i]);
                var r = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(path);
                if (r == null) continue;

                if (selectAll || wantedIds.Contains(r.recipeId))
                {
                    matchedIds.Add(r.recipeId);
                    rootPaths.Add(path);

                    // Include generated folder Prefab, Style, Materials if present
                    string genFolder = $"Assets/VFXForge/Generated/{r.recipeId}";
                    if (AssetDatabase.IsValidFolder(genFolder))
                    {
                        var genGuids = AssetDatabase.FindAssets("", new[] { genFolder });
                        foreach (var g in genGuids)
                        {
                            string gp = AssetDatabase.GUIDToAssetPath(g);
                            if (!AssetDatabase.IsValidFolder(gp)) rootPaths.Add(gp);
                        }
                    }
                }
            }

            // If selectAll, also include all persisted StyleProfiles so style swaps work out-of-the-box
            if (selectAll)
            {
                var styleGuids = AssetDatabase.FindAssets("t:BoundedStyleProfile", new[] { "Assets/VFXForge" });
                foreach (var sg in styleGuids)
                {
                    string sp = AssetDatabase.GUIDToAssetPath(sg);
                    if (!string.IsNullOrEmpty(sp)) rootPaths.Add(sp);
                }
            }

            matchedIds.Sort(StringComparer.OrdinalIgnoreCase);
            var list = new List<string>(rootPaths);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        private static List<string> SyncDocsIntoAssets(string forgeRoot)
        {
            var result = new List<string>();
            string docsAssetFolder = "Assets/VFXForge/Docs";
            EnsureAssetFolder(docsAssetFolder);
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;

            string[] docNames = { "PROGRAMMER_API_GUIDE.md", "AI_AGENT_INTEGRATION.md" };
            bool anyCopied = false;
            foreach (var name in docNames)
            {
                string src = Path.Combine(forgeRoot, "docs", name);
                if (!File.Exists(src)) continue;
                string assetPath = $"{docsAssetFolder}/{name}";
                string dst = Path.Combine(projectRoot, assetPath);
                File.Copy(src, dst, true);
                result.Add(assetPath);
                anyCopied = true;
            }
            if (anyCopied)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            return result;
        }

        private static void WriteStandalonePackageJson(string srcPkgRoot, string dstPath)
        {
            string srcJsonPath = Path.Combine(srcPkgRoot, "package.json");
            Dictionary<string, object> pkgObj;
            if (File.Exists(srcJsonPath))
            {
                pkgObj = VfxMiniJson.Deserialize(File.ReadAllText(srcJsonPath, Encoding.UTF8)) as Dictionary<string, object>
                         ?? new Dictionary<string, object>();
            }
            else
            {
                pkgObj = new Dictionary<string, object>
                {
                    ["name"] = "com.vfxforge.core",
                    ["version"] = "1.0.0",
                    ["displayName"] = "VFX-Forge Core",
                    ["unity"] = "6000.0",
                    ["license"] = "MIT"
                };
            }

            pkgObj["samples"] = new List<object>
            {
                new Dictionary<string, object>
                {
                    ["displayName"] = "Starter VFX Recipes & Prefabs",
                    ["description"] = "Production VFX-Forge Prefabs, Layer 2 Recipes, Layer 3 Style Profiles, and minimal texture/mesh dependencies.",
                    ["path"] = "Samples~/StarterVFX"
                }
            };

            File.WriteAllText(dstPath, VfxMiniJson.Serialize(pkgObj, true), new UTF8Encoding(false));
        }

        private static void CopyDirectoryFiltered(string srcDir, string dstDir)
        {
            if (!Directory.Exists(srcDir)) return;
            Directory.CreateDirectory(dstDir);

            foreach (var file in Directory.GetFiles(srcDir))
            {
                if (IsForbiddenPath(file, out _)) continue;
                string dst = Path.Combine(dstDir, Path.GetFileName(file));
                File.Copy(file, dst, true);
            }
            foreach (var sub in Directory.GetDirectories(srcDir))
            {
                string name = Path.GetFileName(sub);
                if (name.Equals("__pycache__", StringComparison.OrdinalIgnoreCase)) continue;
                CopyDirectoryFiltered(sub, Path.Combine(dstDir, name));
            }
        }

        private static void CopyFileIfExists(string src, string dst)
        {
            if (!File.Exists(src)) return;
            string dir = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(src, dst, true);
        }

        private static bool IsForbiddenPath(string path, out string reason)
        {
            reason = string.Empty;
            if (string.IsNullOrWhiteSpace(path)) return false;
            string lower = path.Replace('\\', '/').ToLowerInvariant();
            foreach (var frag in ForbiddenFragments)
            {
                if (lower.Contains(frag))
                {
                    reason = $"Contains forbidden fragment '{frag}'";
                    return true;
                }
            }
            foreach (var ext in ForbiddenExtensions)
            {
                if (lower.EndsWith(ext, StringComparison.Ordinal))
                {
                    reason = $"Contains forbidden extension '{ext}'";
                    return true;
                }
            }
            return false;
        }

        private static string ComputeFileSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                return BytesToHex(sha.ComputeHash(fs));
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        private static List<object> ToObjList(List<string> src)
        {
            var res = new List<object>(src.Count);
            foreach (var s in src) res.Add(s);
            return res;
        }

        private static string SanitizeFileName(string raw)
        {
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            }
            return sb.ToString();
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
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

        private static string GetForgeRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }

        private static string GetArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return string.Empty;
        }
    }
}
