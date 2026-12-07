using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using VFXForge.Core.Layer1;

namespace VFXForge.Core.Layer7
{
    [Serializable]
    public class BudgetCheckItem
    {
        public string metric;
        public string actual;
        public string limit;
        public bool passed;
    }

    [Serializable]
    public class PerformanceBudgetReport
    {
        public string targetName;
        public string archetype;
        public string timestampUtc;
        public string verdict; // "PASS" or "FAIL"

        public int totalTriangles;
        public int activeParticlesPeak;
        public int particleEmitterCount;
        public int estimatedBatches;
        public int uniqueMaterialCount;
        public int uniqueTextureCount;
        public float estimatedTextureVramMB;
        public int pinkErrorMaterialCount;
        public List<string> pinkErrorDetails = new List<string>();
        public int consoleErrorCount;

        public List<BudgetCheckItem> checks = new List<BudgetCheckItem>();

        public string ToJson(bool prettyPrint = true)
        {
            return JsonUtility.ToJson(this, prettyPrint);
        }
    }

    /// <summary>
    /// Layer 7 Performance Budget Gate.
    /// Measures single-skill geometry, particle peaks, batch count, texture VRAM, pink error shaders,
    /// and console errors against ARCHITECTURE_8LAYER_SPEC redlines.
    /// </summary>
    public static class PerformanceBudgetGate
    {
        public const int MaxTrianglesBurst = 2500;
        public const int MaxTrianglesCompact = 800;
        public const int MaxActiveParticles = 180;
        public const int MaxBatches = 8;
        public const float MaxTextureVramMB = 24.0f;

        public static bool IsPinkOrErrorMaterial(Material mat, out string reason)
        {
            reason = string.Empty;
            if (mat == null)
            {
                reason = "Null material reference";
                return true;
            }
            if (mat.shader == null)
            {
                reason = $"Material '{mat.name}' has null shader";
                return true;
            }
            string shaderName = mat.shader.name ?? string.Empty;
            if (shaderName.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                shaderName.IndexOf("Hidden/InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                reason = $"Material '{mat.name}' fell back to InternalErrorShader (Pink)";
                return true;
            }
            if (!mat.shader.isSupported)
            {
                reason = $"Material '{mat.name}' shader '{shaderName}' is unsupported on current pipeline";
                return true;
            }
            return false;
        }

        public static PerformanceBudgetReport Evaluate(
            GameObject vfxRoot,
            VfxArchetype archetype,
            int observedParticlePeak,
            int consoleErrorCount = 0)
        {
            var report = new PerformanceBudgetReport
            {
                targetName = vfxRoot != null ? vfxRoot.name : "null",
                archetype = archetype.ToString(),
                timestampUtc = DateTime.UtcNow.ToString("O"),
                consoleErrorCount = consoleErrorCount
            };

            if (vfxRoot == null)
            {
                report.verdict = "FAIL";
                report.checks.Add(new BudgetCheckItem { metric = "TargetExists", actual = "null", limit = "non-null", passed = false });
                return report;
            }

            var renderers = vfxRoot.GetComponentsInChildren<Renderer>(true);
            var particleSystems = vfxRoot.GetComponentsInChildren<ParticleSystem>(true);
            var uniqueMaterials = new HashSet<Material>();
            var uniqueTextures = new HashSet<Texture>();
            var batchKeys = new HashSet<string>();

            int totalTris = 0;
            int currentActiveParticles = 0;

            for (int i = 0; i < particleSystems.Length; i++)
            {
                if (particleSystems[i] != null)
                {
                    currentActiveParticles += particleSystems[i].particleCount;
                }
            }

            int peakParticles = Mathf.Max(observedParticlePeak, currentActiveParticles);

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;

                // Materials & Pink check
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (IsPinkOrErrorMaterial(mat, out string reason))
                    {
                        report.pinkErrorMaterialCount++;
                        report.pinkErrorDetails.Add($"{r.name}[{m}]: {reason}");
                    }
                    else
                    {
                        uniqueMaterials.Add(mat);
                        CollectTexturesFromMaterial(mat, uniqueTextures);
                        string batchKey = $"{mat.shader.GetInstanceID()}_{mat.GetInstanceID()}";
                        batchKeys.Add(batchKey);
                    }
                }

                // Triangle count estimate
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        totalTris += CountMeshTriangles(mf.sharedMesh);
                    }
                }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    totalTris += CountMeshTriangles(smr.sharedMesh);
                }
                else if (r is ParticleSystemRenderer psr)
                {
                    var ps = r.GetComponent<ParticleSystem>();
                    int count = ps != null ? Mathf.Max(1, ps.particleCount) : 1;
                    if (psr.renderMode == ParticleSystemRenderMode.Mesh && psr.mesh != null)
                    {
                        totalTris += CountMeshTriangles(psr.mesh) * count;
                    }
                    else
                    {
                        totalTris += 2 * count; // 2 tris per billboard quad
                    }
                }
                else if (r is TrailRenderer || r is LineRenderer)
                {
                    totalTris += 64;
                }
            }

            long totalTexBytes = 0;
            foreach (var tex in uniqueTextures)
            {
                if (tex == null) continue;
                long runtimeBytes = Profiler.GetRuntimeMemorySizeLong(tex);
                if (runtimeBytes <= 0)
                {
                    runtimeBytes = (long)tex.width * tex.height * 4L;
                }
                totalTexBytes += runtimeBytes;
            }

            report.totalTriangles = totalTris;
            report.activeParticlesPeak = peakParticles;
            report.particleEmitterCount = particleSystems.Length;
            report.estimatedBatches = Mathf.Max(uniqueMaterials.Count, batchKeys.Count);
            report.uniqueMaterialCount = uniqueMaterials.Count;
            report.uniqueTextureCount = uniqueTextures.Count;
            report.estimatedTextureVramMB = (float)Math.Round(totalTexBytes / (1024.0 * 1024.0), 3);

            int triLimit = (archetype == VfxArchetype.Burst_Impact || archetype == VfxArchetype.Continuous_Fluid_Env)
                ? MaxTrianglesBurst
                : MaxTrianglesCompact;

            AddCheck(report, "Triangles", $"{report.totalTriangles}", $"<= {triLimit}", report.totalTriangles <= triLimit);
            AddCheck(report, "ActiveParticlesPeak", $"{report.activeParticlesPeak}", $"<= {MaxActiveParticles}", report.activeParticlesPeak <= MaxActiveParticles);
            AddCheck(report, "EstimatedBatches", $"{report.estimatedBatches}", $"<= {MaxBatches}", report.estimatedBatches <= MaxBatches);
            AddCheck(report, "TextureVRAM_MB", $"{report.estimatedTextureVramMB:F2}", $"<= {MaxTextureVramMB:F1}", report.estimatedTextureVramMB <= MaxTextureVramMB);
            AddCheck(report, "PinkErrorMaterials", $"{report.pinkErrorMaterialCount}", "== 0", report.pinkErrorMaterialCount == 0);
            AddCheck(report, "ConsoleErrors", $"{report.consoleErrorCount}", "== 0", report.consoleErrorCount == 0);

            bool allPassed = true;
            for (int i = 0; i < report.checks.Count; i++)
            {
                if (!report.checks[i].passed)
                {
                    allPassed = false;
                    break;
                }
            }
            report.verdict = allPassed ? "PASS" : "FAIL";
            return report;
        }

        private static void AddCheck(PerformanceBudgetReport report, string metric, string actual, string limit, bool passed)
        {
            report.checks.Add(new BudgetCheckItem
            {
                metric = metric,
                actual = actual,
                limit = limit,
                passed = passed
            });
        }

        private static int CountMeshTriangles(Mesh mesh)
        {
            if (mesh == null) return 0;
            int tris = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                tris += (int)(mesh.GetIndexCount(s) / 3);
            }
            return tris;
        }

        private static void CollectTexturesFromMaterial(Material mat, HashSet<Texture> collector)
        {
            if (mat == null || mat.shader == null) return;
            var propNames = mat.GetTexturePropertyNames();
            for (int i = 0; i < propNames.Length; i++)
            {
                var tex = mat.GetTexture(propNames[i]);
                if (tex != null)
                {
                    collector.Add(tex);
                }
            }
        }
    }
}
