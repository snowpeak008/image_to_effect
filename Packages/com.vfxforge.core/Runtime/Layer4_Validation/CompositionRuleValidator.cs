using System;
using System.Collections.Generic;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;

namespace VFXForge.Core.Layer4
{
    public enum ValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    [Serializable]
    public class CompositionValidationIssue
    {
        public string ruleCode;
        public ValidationSeverity severity;
        public string message;
    }

    [Serializable]
    public class CompositionValidationReport
    {
        public string recipeId;
        public bool passed = true;
        public List<CompositionValidationIssue> issues = new List<CompositionValidationIssue>();

        public void AddIssue(string code, ValidationSeverity severity, string msg)
        {
            issues.Add(new CompositionValidationIssue
            {
                ruleCode = code,
                severity = severity,
                message = msg
            });
            if (severity == ValidationSeverity.Error)
            {
                passed = false;
            }
        }
    }

    /// <summary>
    /// Layer 4 Composition Rule Validator.
    /// Verifies style family consistency, spatial lock ratios (1.0~1.3x), lifecycle coherence,
    /// mass hierarchy (60/25/15), and module exclusivity.
    /// </summary>
    public static class CompositionRuleValidator
    {
        public const float MinDecalToPrimaryRatio = 1.0f;
        public const float MaxDecalToPrimaryRatio = 1.3f;

        public static CompositionValidationReport Validate(VfxRecipeAsset recipe)
        {
            var report = new CompositionValidationReport
            {
                recipeId = recipe != null ? recipe.recipeId : "null"
            };

            if (recipe == null)
            {
                report.AddIssue("L4_NULL_RECIPE", ValidationSeverity.Error, "VfxRecipeAsset is null.");
                return report;
            }

            if (recipe.modules == null || recipe.modules.Count == 0)
            {
                report.AddIssue("L4_EMPTY_MODULES", ValidationSeverity.Error, $"Recipe '{recipe.recipeId}' has zero sub-effect modules.");
                return report;
            }

            // 1. Style family consistency (Recipe vs DefaultStyleProfile vs Modules)
            if (recipe.defaultStyleProfile != null && recipe.defaultStyleProfile.styleFamily != recipe.styleFamily)
            {
                report.AddIssue(
                    "L4_STYLE_FAMILY_MISMATCH",
                    ValidationSeverity.Error,
                    $"Recipe '{recipe.recipeId}' ({recipe.styleFamily}) references incompatible StyleProfile '{recipe.defaultStyleProfile.displayName}' ({recipe.defaultStyleProfile.styleFamily})."
                );
            }

            bool hasPrimary = false;
            float primaryRadius = -1f;
            float decalRadius = -1f;
            bool hasLoopModule = false;
            bool hasImpactModule = false;
            var exclusiveTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < recipe.modules.Count; i++)
            {
                var m = recipe.modules[i];
                if (m == null) continue;

                if (m.styleFamily != recipe.styleFamily)
                {
                    report.AddIssue(
                        "L4_MODULE_STYLE_CONFLICT",
                        ValidationSeverity.Error,
                        $"Module '{m.moduleId}' styleFamily ({m.styleFamily}) conflicts with Recipe styleFamily ({recipe.styleFamily})."
                    );
                }

                if (m.massRole == VfxMassRole.Primary)
                {
                    hasPrimary = true;
                    primaryRadius = Mathf.Max(primaryRadius, m.nominalRadius);
                }

                if (m.category == VfxModuleCategory.Ground_Decal_Overlay)
                {
                    decalRadius = Mathf.Max(decalRadius, m.nominalRadius);
                }

                if (m.participatesInLoop) hasLoopModule = true;
                if (m.triggerOnlyOnImpact) hasImpactModule = true;

                // Exclusive group conflict check
                if (!string.IsNullOrWhiteSpace(m.exclusiveGroupTag))
                {
                    if (!exclusiveTags.Add(m.exclusiveGroupTag))
                    {
                        report.AddIssue(
                            "L4_MODULE_EXCLUSIVE_CONFLICT",
                            ValidationSeverity.Error,
                            $"Multiple modules claim mutually exclusive group tag '{m.exclusiveGroupTag}'."
                        );
                    }
                }
            }

            // 2. Mass hierarchy rule
            if (!hasPrimary)
            {
                report.AddIssue("L4_MISSING_PRIMARY_MASS", ValidationSeverity.Error, "Recipe must declare at least one Primary mass module (60%~70% silhouette anchor).");
            }

            // 3. Spatial lock ratio: Ground Decal vs Primary body = 1.0 ~ 1.3x
            if ((recipe.archetype == VfxArchetype.Burst_Impact || recipe.archetype == VfxArchetype.Zone_Shield_Aura) &&
                primaryRadius > 0.01f && decalRadius > 0.01f)
            {
                float ratio = decalRadius / primaryRadius;
                if (ratio < MinDecalToPrimaryRatio || ratio > MaxDecalToPrimaryRatio)
                {
                    report.AddIssue(
                        "L4_SPATIAL_LOCK_RATIO",
                        ValidationSeverity.Error,
                        $"Ground Decal radius ({decalRadius:F2}m) / Primary radius ({primaryRadius:F2}m) = {ratio:F2}x, outside required 1.00x~1.30x spatial lock range."
                    );
                }
            }

            // 4. Lifecycle coherence
            if (recipe.lifecycleMode == VfxLifecycleMode.StartLoopEnd && !hasLoopModule)
            {
                report.AddIssue(
                    "L4_LIFECYCLE_MISSING_LOOP",
                    ValidationSeverity.Warning,
                    "StartLoopEnd recipe has no module marked participatesInLoop=true."
                );
            }

            if (recipe.lifecycleMode == VfxLifecycleMode.CastTravelImpact && !hasImpactModule)
            {
                report.AddIssue(
                    "L4_LIFECYCLE_MISSING_IMPACT",
                    ValidationSeverity.Warning,
                    "CastTravelImpact recipe has no module marked triggerOnlyOnImpact=true."
                );
            }

            return report;
        }
    }
}
