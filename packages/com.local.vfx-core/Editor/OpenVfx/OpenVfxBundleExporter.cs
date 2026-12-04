using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Local.VfxCore.Editor.ParamTool;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Editor.OpenVfx
{
    public sealed class OpenVfxExportOptions
    {
        public string IdOverride { get; set; }
        public string DisplayNameOverride { get; set; }
        public string Category { get; set; } = "burst";
        public string StyleProfile { get; set; } = OpenVfxSchemaConstants.StyleStylizedPbr;
        public int CurveSampleCount { get; set; } = 9;
    }

    public sealed class OpenVfxExportResult
    {
        public string SourcePrefabPath { get; set; }
        public string OutputBundleDir { get; set; }
        public string SpecJsonPath { get; set; }
        public OpenVfxSpec Spec { get; set; }
        public int LayerCount { get; set; }
        public int MaterialCount { get; set; }
        public int MeshCount { get; set; }
        public int TextureCount { get; set; }
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Exports any Unity 6 VFX Prefab into a self-contained, engine-agnostic .vfxbundle/ directory
    /// containing vfx_spec.v1.json, meshes/*.obj (rhs_y_up), and lossless textures/*.png (with full Alpha).
    /// Never modifies the source Prefab or any source project assets.
    /// </summary>
    public static class OpenVfxBundleExporter
    {
        private sealed class ExportContext
        {
            public string BundleDir;
            public string MeshesDir;
            public string TexturesDir;
            public OpenVfxSpec Spec;
            public OpenVfxExportOptions Options;
            public List<string> Warnings = new List<string>();

            public Dictionary<Mesh, string> MeshToId = new Dictionary<Mesh, string>();
            public HashSet<string> UsedMeshIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<Texture, string> TextureToId = new Dictionary<Texture, string>();
            public HashSet<string> UsedTextureIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<Material, string> MaterialToId = new Dictionary<Material, string>();
            public HashSet<string> UsedMaterialIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> UsedLayerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public static OpenVfxExportResult ExportPrefabToBundle(
            string prefabAssetPath,
            string outputBundleDir,
            OpenVfxExportOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(prefabAssetPath))
            {
                throw new ArgumentException("Source prefab asset path cannot be empty.", nameof(prefabAssetPath));
            }

            if (string.IsNullOrWhiteSpace(outputBundleDir))
            {
                throw new ArgumentException("Output bundle directory cannot be empty.", nameof(outputBundleDir));
            }

            string normalizedPrefabPath = prefabAssetPath.Trim().Replace('\\', '/');
            options = options ?? new OpenVfxExportOptions();

            GameObject root = PrefabUtility.LoadPrefabContents(normalizedPrefabPath);
            if (root == null)
            {
                throw new FileNotFoundException($"Could not load Unity Prefab at '{normalizedPrefabPath}'.", normalizedPrefabPath);
            }

            try
            {
                string fullBundleDir = Path.GetFullPath(outputBundleDir);
                string meshesDir = Path.Combine(fullBundleDir, "meshes");
                string texturesDir = Path.Combine(fullBundleDir, "textures");
                Directory.CreateDirectory(fullBundleDir);
                Directory.CreateDirectory(meshesDir);
                Directory.CreateDirectory(texturesDir);

                string stem = Path.GetFileNameWithoutExtension(normalizedPrefabPath);
                string effectId = OpenVfxSchemaConstants.SanitizeIdentifier(
                    !string.IsNullOrWhiteSpace(options.IdOverride) ? options.IdOverride : stem,
                    "fx_exported");

                var spec = new OpenVfxSpec
                {
                    SchemaVersion = OpenVfxSchemaConstants.SchemaVersion,
                    Id = effectId,
                    DisplayName = !string.IsNullOrWhiteSpace(options.DisplayNameOverride) ? options.DisplayNameOverride : stem,
                    Dimension = "3D",
                    Category = InferCategory(options.Category, stem),
                    StyleProfile = OpenVfxStylePresets.IsSupportedStyle(options.StyleProfile)
                        ? options.StyleProfile
                        : OpenVfxSchemaConstants.StyleStylizedPbr,
                    SupportedStyles = new List<string>(OpenVfxSchemaConstants.AllStyles)
                };

                var ctx = new ExportContext
                {
                    BundleDir = fullBundleDir,
                    MeshesDir = meshesDir,
                    TexturesDir = texturesDir,
                    Spec = spec,
                    Options = options
                };

                float maxDuration = 0f;
                bool anyLoop = false;
                float maxWarmup = 0f;

                TraverseAndExport(root.transform, root.transform, ctx, ref maxDuration, ref anyLoop, ref maxWarmup);

                if (spec.Layers.Count == 0)
                {
                    ctx.Warnings.Add("No ParticleSystem, MeshRenderer, or Light layers found; emitted placeholder static_mesh layer.");
                    spec.Layers.Add(new OpenVfxLayerSpec
                    {
                        Id = "placeholder_root",
                        Role = "static_mesh",
                        Enabled = root.activeSelf
                    });
                }

                spec.Timing = new OpenVfxTiming
                {
                    Duration = maxDuration > 0.05f ? maxDuration : 2.0f,
                    Loop = anyLoop,
                    Warmup = maxWarmup,
                    PeakTime = Math.Min(maxDuration > 0.05f ? maxDuration * 0.25f : 0.25f, 1.0f)
                };

                spec.EngineHints = OpenVfxShaderRegistry.BuildDefaultEngineHints(spec);

                string specJsonPath = Path.Combine(fullBundleDir, OpenVfxSchemaConstants.SpecFileName);
                File.WriteAllText(specJsonPath, spec.ToJsonString(true), new UTF8Encoding(false));

                var result = new OpenVfxExportResult
                {
                    SourcePrefabPath = normalizedPrefabPath,
                    OutputBundleDir = fullBundleDir,
                    SpecJsonPath = specJsonPath,
                    Spec = spec,
                    LayerCount = spec.Layers.Count,
                    MaterialCount = spec.Materials.Count,
                    MeshCount = spec.Assets.Meshes.Count,
                    TextureCount = spec.Assets.Textures.Count
                };
                result.Warnings.AddRange(ctx.Warnings);
                return result;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void TraverseAndExport(
            Transform current,
            Transform root,
            ExportContext ctx,
            ref float maxDuration,
            ref bool anyLoop,
            ref float maxWarmup)
        {
            GameObject go = current.gameObject;
            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            MeshFilter mf = go.GetComponent<MeshFilter>();
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            Light lt = go.GetComponent<Light>();

            if (ps != null && psr != null)
            {
                OpenVfxLayerSpec layer = ExportParticleLayer(go, root, ps, psr, ctx, ref maxDuration, ref anyLoop, ref maxWarmup);
                ctx.Spec.Layers.Add(layer);
            }
            else if (mf != null && mr != null)
            {
                OpenVfxLayerSpec layer = ExportMeshLayer(go, root, mf, mr, ctx);
                ctx.Spec.Layers.Add(layer);
            }

            if (lt != null)
            {
                OpenVfxLayerSpec lightLayer = ExportLightLayer(go, root, lt, ctx);
                ctx.Spec.Layers.Add(lightLayer);
            }

            for (int i = 0; i < current.childCount; i++)
            {
                TraverseAndExport(current.GetChild(i), root, ctx, ref maxDuration, ref anyLoop, ref maxWarmup);
            }
        }

        private static OpenVfxLayerSpec ExportParticleLayer(
            GameObject go,
            Transform root,
            ParticleSystem ps,
            ParticleSystemRenderer psr,
            ExportContext ctx,
            ref float maxDuration,
            ref bool anyLoop,
            ref float maxWarmup)
        {
            var main = ps.main;
            var emission = ps.emission;
            var shape = ps.shape;

            string materialId = ExportMaterialIfPresent(psr.sharedMaterial, ctx, out string contractId);
            string meshId = null;

            string role = "billboard_emitter";
            if (string.Equals(contractId, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase))
            {
                role = "distortion_shell";
            }
            else if (psr.renderMode == ParticleSystemRenderMode.Mesh && psr.mesh != null)
            {
                role = "mesh_emitter";
                meshId = ExportMeshIfNonBuiltin(psr.mesh, ctx);
            }
            else if (ps.trails.enabled || string.Equals(contractId, OpenVfxSchemaConstants.ContractRibbonTrail, StringComparison.OrdinalIgnoreCase))
            {
                role = "ribbon_trail";
            }

            float delay = ExtractMinMaxScalar(main.startDelay, 0f);
            OpenVfxRange lifetime = ExtractMinMaxRange(main.startLifetime, 1.0f);
            float layerEnd = delay + main.duration + lifetime.Max;
            if (layerEnd > maxDuration) maxDuration = layerEnd;
            if (main.loop) anyLoop = true;
            if (main.prewarm && main.duration > maxWarmup) maxWarmup = main.duration;

            var layer = new OpenVfxLayerSpec
            {
                Id = AllocateUniqueId(go.name, "ps_layer", ctx.UsedLayerIds),
                Role = role,
                Enabled = go.activeSelf,
                MeshId = meshId,
                MaterialId = materialId,
                Transform = ComputeRelativeTransform(go.transform, root),
                Timing = new OpenVfxLayerTimingSpec
                {
                    Delay = Math.Max(0f, delay),
                    Lifetime = lifetime,
                    Duration = main.duration
                },
                Emission = ExtractEmissionSpec(main, emission),
                Motion = ExtractMotionSpec(ps, psr, main, shape)
            };

            // Sample curves to normalized [[t, v], ...]
            int samples = Math.Max(2, ctx.Options.CurveSampleCount);
            if (ps.sizeOverLifetime.enabled)
            {
                var scaleCurve = SampleMinMaxCurve(ps.sizeOverLifetime.size, samples);
                if (scaleCurve != null) layer.Curves["scaleOverLifetime"] = scaleCurve;
            }

            if (ps.colorOverLifetime.enabled)
            {
                var alphaCurve = SampleAlphaOverLifetime(ps.colorOverLifetime.color, samples);
                if (alphaCurve != null) layer.Curves["alphaOverLifetime"] = alphaCurve;
            }

            if (ps.velocityOverLifetime.enabled)
            {
                var speedCurve = SampleMinMaxCurve(ps.velocityOverLifetime.speedModifier, samples);
                if (speedCurve != null && !IsConstantCurveNear(speedCurve, 1f))
                {
                    layer.Curves["speedOverLifetime"] = speedCurve;
                }
            }

            if (ps.customData.enabled && ps.customData.GetMode(ParticleSystemCustomData.Custom1) == ParticleSystemCustomDataMode.Vector)
            {
                int compCount = ps.customData.GetVectorComponentCount(ParticleSystemCustomData.Custom1);
                if (compCount >= 1)
                {
                    var cx = SampleMinMaxCurve(ps.customData.GetVector(ParticleSystemCustomData.Custom1, 0), samples);
                    if (cx != null)
                    {
                        layer.Curves["custom1X"] = cx;
                        if (!string.Equals(contractId, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase))
                        {
                            layer.Curves["dissolveOverLifetime"] = OpenVfxJsonHelpers.CloneCurve(cx);
                        }
                    }
                }
                if (compCount >= 2)
                {
                    var cy = SampleMinMaxCurve(ps.customData.GetVector(ParticleSystemCustomData.Custom1, 1), samples);
                    if (cy != null) layer.Curves["custom1Y"] = cy;
                }
                if (compCount >= 3)
                {
                    var cz = SampleMinMaxCurve(ps.customData.GetVector(ParticleSystemCustomData.Custom1, 2), samples);
                    if (cz != null) layer.Curves["custom1Z"] = cz;
                }
                if (compCount >= 4)
                {
                    var cw = SampleMinMaxCurve(ps.customData.GetVector(ParticleSystemCustomData.Custom1, 3), samples);
                    if (cw != null) layer.Curves["custom1W"] = cw;
                }
            }

            return layer;
        }

        private static OpenVfxLayerSpec ExportMeshLayer(
            GameObject go,
            Transform root,
            MeshFilter mf,
            MeshRenderer mr,
            ExportContext ctx)
        {
            string materialId = ExportMaterialIfPresent(mr.sharedMaterial, ctx, out string contractId);
            string meshId = ExportMeshIfNonBuiltin(mf.sharedMesh, ctx);
            bool isDecal = string.Equals(contractId, OpenVfxSchemaConstants.ContractGroundDecal, StringComparison.OrdinalIgnoreCase);

            var layer = new OpenVfxLayerSpec
            {
                Id = AllocateUniqueId(go.name, isDecal ? "decal_layer" : "mesh_layer", ctx.UsedLayerIds),
                Role = isDecal ? "decal_projector" : "static_mesh",
                Enabled = go.activeSelf,
                MeshId = meshId,
                MaterialId = materialId,
                Transform = ComputeRelativeTransform(go.transform, root),
                Timing = new OpenVfxLayerTimingSpec
                {
                    Delay = 0f,
                    Lifetime = OpenVfxRange.Constant(2.0f)
                }
            };

            if (isDecal)
            {
                Vector3 scale = go.transform.lossyScale;
                layer.Decal = new OpenVfxDecalSpec
                {
                    Size = new[]
                    {
                        Math.Max(0.1f, Math.Abs(scale.x)),
                        Math.Max(0.1f, Math.Abs(scale.y)),
                        Math.Max(0.1f, Math.Abs(scale.z))
                    },
                    ProjectionMode = "depth_volume"
                };
            }

            return layer;
        }

        private static OpenVfxLayerSpec ExportLightLayer(GameObject go, Transform root, Light lt, ExportContext ctx)
        {
            return new OpenVfxLayerSpec
            {
                Id = AllocateUniqueId(go.name + "_light", "point_light", ctx.UsedLayerIds),
                Role = "point_light",
                Enabled = go.activeSelf && lt.enabled,
                Transform = ComputeRelativeTransform(go.transform, root),
                Timing = new OpenVfxLayerTimingSpec
                {
                    Delay = 0f,
                    Lifetime = OpenVfxRange.Constant(1.5f)
                },
                Light = new OpenVfxLightSpec
                {
                    Color = new[] { lt.color.r, lt.color.g, lt.color.b, lt.color.a },
                    Intensity = Math.Max(0f, lt.intensity),
                    Range = Math.Max(0.1f, lt.range)
                }
            };
        }

        private static string ExportMeshIfNonBuiltin(Mesh mesh, ExportContext ctx)
        {
            if (mesh == null) return null;
            if (ctx.MeshToId.TryGetValue(mesh, out string existingId)) return existingId;

            string assetPath = AssetDatabase.GetAssetPath(mesh);
            if (IsBuiltinUnityAssetPath(assetPath))
            {
                ctx.Warnings.Add($"Skipped exporting Unity built-in mesh '{mesh.name}' ({assetPath}).");
                return null;
            }

            string meshId = AllocateUniqueId(mesh.name, "mesh", ctx.UsedMeshIds);
            string relPath = $"meshes/{meshId}.obj";
            string fullPath = Path.Combine(ctx.MeshesDir, $"{meshId}.obj");

            OpenVfxObjCodec.ExportUnityMeshToObj(mesh, fullPath, convertUnityLhsToRhs: true, overrideName: meshId);

            bool hasAlphaFade = CheckMeshHasVertexAlphaFade(mesh);
            ctx.Spec.Assets.Meshes.Add(new OpenVfxMeshAsset
            {
                Id = meshId,
                Path = relPath,
                Format = "obj",
                CoordSpace = OpenVfxSchemaConstants.CoordRhsYUp,
                HasVertexColorFade = hasAlphaFade
            });

            ctx.MeshToId[mesh] = meshId;
            return meshId;
        }

        private static string ExportTextureLossless(Texture tex, string semanticRole, ExportContext ctx)
        {
            if (tex == null) return null;
            if (ctx.TextureToId.TryGetValue(tex, out string existingId)) return existingId;

            string assetPath = AssetDatabase.GetAssetPath(tex);
            if (IsBuiltinUnityAssetPath(assetPath))
            {
                ctx.Warnings.Add($"Skipped exporting Unity built-in texture '{tex.name}' ({assetPath}).");
                return null;
            }

            string texId = AllocateUniqueId(tex.name, "tex", ctx.UsedTextureIds);
            string relPath = $"textures/{texId}.png";
            string dstPngPath = Path.Combine(ctx.TexturesDir, $"{texId}.png");

            bool isSrgb = true;
            string wrap = "repeat";
            string filter = "bilinear";
            bool mipmaps = true;
            bool alphaIsTransparency = false;

            TextureImporter importer = !string.IsNullOrEmpty(assetPath)
                ? AssetImporter.GetAtPath(assetPath) as TextureImporter
                : null;

            if (importer != null)
            {
                isSrgb = importer.sRGBTexture;
                wrap = MapWrapMode(importer.wrapMode);
                filter = MapFilterMode(importer.filterMode);
                mipmaps = importer.mipmapEnabled;
                alphaIsTransparency = importer.alphaIsTransparency;
            }
            else
            {
                wrap = MapWrapMode(tex.wrapMode);
                filter = MapFilterMode(tex.filterMode);
                if (semanticRole == "dissolve" || semanticRole == "distort" || semanticRole == "normal")
                {
                    isSrgb = false;
                }
            }

            bool copiedDirectly = false;
            if (!string.IsNullOrEmpty(assetPath))
            {
                string srcDiskPath = Path.GetFullPath(assetPath);
                if (File.Exists(srcDiskPath) &&
                    string.Equals(Path.GetExtension(srcDiskPath), ".png", StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(srcDiskPath, dstPngPath, true);
                    copiedDirectly = true;
                }
            }

            if (!copiedDirectly)
            {
                WriteTextureToPngViaRenderTexture(tex, dstPngPath, isSrgb);
            }

            var texAsset = new OpenVfxTextureAsset
            {
                Id = texId,
                Path = relPath,
                Role = NormalizeTextureRole(semanticRole),
                ColorSpace = isSrgb ? "sRGB" : "linear",
                Wrap = wrap,
                Filter = filter,
                Mipmaps = mipmaps,
                AlphaIsTransparency = alphaIsTransparency
            };
            if (texAsset.Role == "lut")
            {
                texAsset.LutRowCount = 4;
            }

            ctx.Spec.Assets.Textures.Add(texAsset);
            ctx.TextureToId[tex] = texId;
            return texId;
        }

        private static void WriteTextureToPngViaRenderTexture(Texture source, string dstPngPath, bool isSrgb)
        {
            int width = Math.Max(1, source.width);
            int height = Math.Max(1, source.height);

            RenderTextureReadWrite rw = isSrgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, rw);
            RenderTexture prevActive = RenderTexture.active;
            Texture2D readable = null;

            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                readable = new Texture2D(width, height, TextureFormat.RGBA32, false, !isSrgb);
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                readable.Apply(false, false);

                byte[] pngBytes = ImageConversion.EncodeToPNG(readable);
                if (pngBytes == null || pngBytes.Length == 0)
                {
                    throw new InvalidOperationException($"Failed to encode texture '{source.name}' to PNG.");
                }
                File.WriteAllBytes(dstPngPath, pngBytes);
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (readable != null)
                {
                    UnityEngine.Object.DestroyImmediate(readable);
                }
            }
        }

        private static string ExportMaterialIfPresent(Material mat, ExportContext ctx, out string contractId)
        {
            contractId = OpenVfxSchemaConstants.ContractFlowDissolve;
            if (mat == null) return null;

            if (ctx.MaterialToId.TryGetValue(mat, out string existingId))
            {
                for (int i = 0; i < ctx.Spec.Materials.Count; i++)
                {
                    if (ctx.Spec.Materials[i].Id == existingId)
                    {
                        contractId = ctx.Spec.Materials[i].ShaderContract;
                        break;
                    }
                }
                return existingId;
            }

            string shaderName = mat.shader != null ? mat.shader.name : string.Empty;
            OpenVfxShaderContractInfo info;
            if (!OpenVfxShaderRegistry.TryGetByUnityShaderName(shaderName, out info))
            {
                ctx.Warnings.Add($"Material '{mat.name}' uses unmapped shader '{shaderName}'; defaulted shaderContract to '{OpenVfxSchemaConstants.ContractFlowDissolve}'.");
                OpenVfxShaderRegistry.TryGetByContract(OpenVfxSchemaConstants.ContractFlowDissolve, out info);
            }

            contractId = info.ContractId;
            string matId = AllocateUniqueId(mat.name, "mat", ctx.UsedMaterialIds);

            var matSpec = new OpenVfxMaterialSpec
            {
                Id = matId,
                ShaderContract = info.ContractId,
                BlendMode = DetectBlendMode(mat, info),
                CullMode = DetectCullMode(mat, info),
                ColorTint = ExtractPrimaryColor(mat, info),
                EmissionIntensity = ExtractEmissionIntensity(mat, info),
                UseCustomStreams = mat.IsKeywordEnabled("_USE_CUSTOM_STREAMS") ||
                                   (mat.HasProperty("_UseCustomStreams") && mat.GetFloat("_UseCustomStreams") > 0.5f)
            };

            // Semantic texture slots
            var exportedTexProps = new HashSet<string>(StringComparer.Ordinal);
            if (info.TextureSlots != null)
            {
                for (int i = 0; i < info.TextureSlots.Length; i++)
                {
                    OpenVfxTextureSlotBinding slot = info.TextureSlots[i];
                    if (matSpec.Textures.ContainsKey(slot.SemanticSlot)) continue;

                    string matchedProp = FindFirstMaterialProperty(mat, slot.UnityPropertyCandidates);
                    if (string.IsNullOrEmpty(matchedProp) || !exportedTexProps.Add(matchedProp)) continue;

                    Texture tex = mat.GetTexture(matchedProp);
                    if (tex == null) continue;

                    string texId = ExportTextureLossless(tex, slot.SemanticSlot, ctx);
                    if (!string.IsNullOrEmpty(texId))
                    {
                        matSpec.Textures[slot.SemanticSlot] = texId;
                        Vector2 scale = mat.GetTextureScale(matchedProp);
                        Vector2 offset = mat.GetTextureOffset(matchedProp);
                        if (Math.Abs(scale.x - 1f) > 1e-4f || Math.Abs(scale.y - 1f) > 1e-4f ||
                            Math.Abs(offset.x) > 1e-4f || Math.Abs(offset.y) > 1e-4f)
                        {
                            matSpec.Params[slot.SemanticSlot + "TilingOffset"] = OpenVfxJsonHelpers.FloatArrayToJson(
                                new[] { scale.x, scale.y, offset.x, offset.y });
                        }
                    }
                }
            }

            // Semantic parameters
            if (info.ParamBindings != null)
            {
                var exportedProps = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < info.ParamBindings.Length; i++)
                {
                    OpenVfxParamBinding binding = info.ParamBindings[i];
                    string matchedProp = FindFirstMaterialProperty(mat, binding.UnityPropertyCandidates);
                    if (string.IsNullOrEmpty(matchedProp) || !exportedProps.Add(matchedProp)) continue;

                    JsonValue val = ReadShaderPropertyAsJson(mat, matchedProp, binding.KeywordWhenTrue);
                    if (val != null)
                    {
                        matSpec.Params[binding.SemanticName] = val;
                    }
                }
            }

            ctx.Spec.Materials.Add(matSpec);
            ctx.MaterialToId[mat] = matId;
            return matId;
        }

        private static JsonValue ReadShaderPropertyAsJson(Material mat, string propName, string keywordWhenTrue)
        {
            Shader shader = mat.shader;
            if (shader == null) return null;

            int propIdx = shader.FindPropertyIndex(propName);
            if (propIdx < 0) return null;

            ShaderPropertyType propType = shader.GetPropertyType(propIdx);
            switch (propType)
            {
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    float fVal = mat.GetFloat(propName);
                    if (!string.IsNullOrEmpty(keywordWhenTrue))
                    {
                        bool enabled = fVal > 0.5f || mat.IsKeywordEnabled(keywordWhenTrue);
                        return JsonValue.FromBool(enabled);
                    }
                    return JsonValue.FromFloat(fVal);

                case ShaderPropertyType.Int:
                    return JsonValue.FromInt(mat.GetInteger(propName));

                case ShaderPropertyType.Color:
                    Color c = mat.GetColor(propName);
                    return OpenVfxJsonHelpers.FloatArrayToJson(new[] { c.r, c.g, c.b, c.a });

                case ShaderPropertyType.Vector:
                    Vector4 v = mat.GetVector(propName);
                    return OpenVfxJsonHelpers.FloatArrayToJson(new[] { v.x, v.y, v.z, v.w });

                default:
                    return null;
            }
        }

        private static string DetectBlendMode(Material mat, OpenVfxShaderContractInfo info)
        {
            if (string.Equals(info.ContractId, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase))
            {
                return "alpha";
            }

            if (mat.HasProperty("_SrcBlend") && mat.HasProperty("_DstBlend"))
            {
                int src = Mathf.RoundToInt(mat.GetFloat("_SrcBlend"));
                int dst = Mathf.RoundToInt(mat.GetFloat("_DstBlend"));

                if (src == (int)BlendMode.SrcAlpha && dst == (int)BlendMode.One) return "additive";
                if (src == (int)BlendMode.OneMinusDstColor && dst == (int)BlendMode.One) return "soft_additive";
                if (src == (int)BlendMode.One && dst == (int)BlendMode.OneMinusSrcAlpha) return "premultiplied";
                if (src == (int)BlendMode.DstColor && dst == (int)BlendMode.Zero) return "multiply";
                if (src == (int)BlendMode.One && dst == (int)BlendMode.Zero)
                {
                    return mat.IsKeywordEnabled("_ALPHATEST_ON") ? "alpha_clip" : "opaque";
                }
                if (src == (int)BlendMode.SrcAlpha && dst == (int)BlendMode.OneMinusSrcAlpha) return "alpha";
            }

            return info.DefaultBlendMode ?? "alpha";
        }

        private static string DetectCullMode(Material mat, OpenVfxShaderContractInfo info)
        {
            if (mat.HasProperty("_Cull"))
            {
                int cull = Mathf.RoundToInt(mat.GetFloat("_Cull"));
                if (cull == (int)CullMode.Off) return "off";
                if (cull == (int)CullMode.Front) return "front";
                if (cull == (int)CullMode.Back) return "back";
            }
            return info.DefaultCullMode ?? "off";
        }

        private static float[] ExtractPrimaryColor(Material mat, OpenVfxShaderContractInfo info)
        {
            string prop = FindFirstMaterialProperty(mat, info.PrimaryColorProperties);
            if (!string.IsNullOrEmpty(prop))
            {
                Color c = mat.GetColor(prop);
                return new[] { c.r, c.g, c.b, c.a };
            }
            return new[] { 1f, 1f, 1f, 1f };
        }

        private static float? ExtractEmissionIntensity(Material mat, OpenVfxShaderContractInfo info)
        {
            string prop = FindFirstMaterialProperty(mat, info.EmissionProperties);
            if (!string.IsNullOrEmpty(prop))
            {
                return Math.Max(0f, mat.GetFloat(prop));
            }
            return null;
        }

        private static OpenVfxEmissionSpec ExtractEmissionSpec(ParticleSystem.MainModule main, ParticleSystem.EmissionModule emission)
        {
            var spec = new OpenVfxEmissionSpec
            {
                MaxParticles = Math.Max(1, main.maxParticles)
            };

            if (emission.enabled)
            {
                spec.RateOverTime = Math.Max(0f, ExtractMinMaxScalar(emission.rateOverTime, 0f));
                float rod = Math.Max(0f, ExtractMinMaxScalar(emission.rateOverDistance, 0f));
                if (rod > 0f) spec.RateOverDistance = rod;

                int burstCount = emission.burstCount;
                if (burstCount > 0)
                {
                    var bursts = new ParticleSystem.Burst[burstCount];
                    emission.GetBursts(bursts);

                    if (burstCount == 1 && bursts[0].time <= 1e-4f && bursts[0].cycleCount <= 1)
                    {
                        spec.BurstCount = Math.Max(0, Mathf.RoundToInt(ExtractMinMaxScalar(bursts[0].count, 0f)));
                    }
                    else
                    {
                        spec.Bursts = new List<OpenVfxBurstSpec>(burstCount);
                        for (int i = 0; i < burstCount; i++)
                        {
                            int count = Math.Max(1, Mathf.RoundToInt(ExtractMinMaxScalar(bursts[i].count, 1f)));
                            var bSpec = new OpenVfxBurstSpec
                            {
                                Time = Math.Max(0f, bursts[i].time),
                                Count = count
                            };
                            if (bursts[i].cycleCount > 1)
                            {
                                bSpec.Cycles = bursts[i].cycleCount;
                                bSpec.Interval = Math.Max(0f, bursts[i].repeatInterval);
                            }
                            spec.Bursts.Add(bSpec);
                        }
                    }
                }
            }
            else
            {
                spec.RateOverTime = 0f;
            }

            return spec;
        }

        private static OpenVfxMotionSpec ExtractMotionSpec(
            ParticleSystem ps,
            ParticleSystemRenderer psr,
            ParticleSystem.MainModule main,
            ParticleSystem.ShapeModule shape)
        {
            var motion = new OpenVfxMotionSpec
            {
                Speed = ExtractMinMaxRange(main.startSpeed, 0f),
                Gravity = ExtractMinMaxScalar(main.gravityModifier, 0f),
                StartSize = ExtractMinMaxRange(main.startSize, 1f),
                SimulationSpace = main.simulationSpace == ParticleSystemSimulationSpace.World ? "world" : "local",
                Alignment = MapAlignment(psr.alignment)
            };

            OpenVfxRange rotRad = ExtractMinMaxRange(main.startRotation, 0f);
            if (Math.Abs(rotRad.Min) > 1e-4f || Math.Abs(rotRad.Max) > 1e-4f)
            {
                motion.StartRotation = new OpenVfxRange(rotRad.Min * Mathf.Rad2Deg, rotRad.Max * Mathf.Rad2Deg);
            }

            if (ps.rotationOverLifetime.enabled)
            {
                OpenVfxRange angRad = ExtractMinMaxRange(ps.rotationOverLifetime.z, 0f);
                motion.AngularVelocity = new OpenVfxRange(angRad.Min * Mathf.Rad2Deg, angRad.Max * Mathf.Rad2Deg);
            }

            if (ps.limitVelocityOverLifetime.enabled)
            {
                float drag = ExtractMinMaxScalar(ps.limitVelocityOverLifetime.drag, 0f);
                if (drag > 0f) motion.Drag = drag;
            }

            if (ps.noise.enabled)
            {
                motion.NoiseStrength = Math.Max(0f, ExtractMinMaxScalar(ps.noise.strength, 0f));
                motion.NoiseFrequency = Math.Max(0f, ps.noise.frequency);
            }

            if (shape.enabled)
            {
                motion.Shape = MapShapeType(shape.shapeType);
                motion.ShapeRadius = Math.Max(0f, shape.radius);
                if (shape.shapeType == ParticleSystemShapeType.Cone || shape.shapeType == ParticleSystemShapeType.ConeVolume)
                {
                    motion.ShapeAngle = Mathf.Clamp(shape.angle, 0f, 180f);
                }
            }
            else
            {
                motion.Shape = "point";
            }

            return motion;
        }

        private static OpenVfxTransformSpec ComputeRelativeTransform(Transform node, Transform root)
        {
            if (node == root)
            {
                return new OpenVfxTransformSpec
                {
                    Position = new[] { 0f, 0f, 0f },
                    RotationEuler = new[] { 0f, 0f, 0f },
                    Scale = new[] { node.localScale.x, node.localScale.y, node.localScale.z }
                };
            }

            Matrix4x4 rel = root.worldToLocalMatrix * node.localToWorldMatrix;
            Vector3 pos = rel.GetColumn(3);
            Vector3 euler = rel.rotation.eulerAngles;
            Vector3 scale = rel.lossyScale;

            return new OpenVfxTransformSpec
            {
                Position = new[] { pos.x, pos.y, pos.z },
                RotationEuler = new[] { euler.x, euler.y, euler.z },
                Scale = new[] { scale.x, scale.y, scale.z }
            };
        }

        private static List<float[]> SampleMinMaxCurve(ParticleSystem.MinMaxCurve curve, int samples)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return new List<float[]>
                    {
                        new[] { 0f, curve.constant },
                        new[] { 1f, curve.constant }
                    };

                case ParticleSystemCurveMode.TwoConstants:
                    float avg = 0.5f * (curve.constantMin + curve.constantMax);
                    return new List<float[]>
                    {
                        new[] { 0f, avg },
                        new[] { 1f, avg }
                    };

                case ParticleSystemCurveMode.Curve:
                    return SampleAnimationCurve(curve.curve, curve.curveMultiplier, samples);

                case ParticleSystemCurveMode.TwoCurves:
                    var list = new List<float[]>(samples);
                    for (int i = 0; i < samples; i++)
                    {
                        float t = samples > 1 ? (float)i / (samples - 1) : 0f;
                        float a = curve.curveMin != null ? curve.curveMin.Evaluate(t) : 0f;
                        float b = curve.curveMax != null ? curve.curveMax.Evaluate(t) : a;
                        list.Add(new[] { t, 0.5f * (a + b) * curve.curveMultiplier });
                    }
                    return SimplifyCollinearKeyframes(list);

                default:
                    return null;
            }
        }

        private static List<float[]> SampleAnimationCurve(AnimationCurve curve, float multiplier, int samples)
        {
            if (curve == null || curve.length == 0) return null;

            if (curve.length <= samples)
            {
                var direct = new List<float[]>(curve.length + 2);
                Keyframe[] keys = curve.keys;
                if (keys[0].time > 1e-4f)
                {
                    direct.Add(new[] { 0f, curve.Evaluate(0f) * multiplier });
                }
                for (int i = 0; i < keys.Length; i++)
                {
                    float t = Mathf.Clamp01(keys[i].time);
                    direct.Add(new[] { t, keys[i].value * multiplier });
                }
                if (keys[keys.Length - 1].time < 1f - 1e-4f)
                {
                    direct.Add(new[] { 1f, curve.Evaluate(1f) * multiplier });
                }
                return EnsureAtLeastTwoKeys(direct);
            }

            var sampled = new List<float[]>(samples);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / (samples - 1);
                sampled.Add(new[] { t, curve.Evaluate(t) * multiplier });
            }
            return SimplifyCollinearKeyframes(sampled);
        }

        private static List<float[]> SampleAlphaOverLifetime(ParticleSystem.MinMaxGradient grad, int samples)
        {
            switch (grad.mode)
            {
                case ParticleSystemGradientMode.Color:
                    return new List<float[]>
                    {
                        new[] { 0f, grad.color.a },
                        new[] { 1f, grad.color.a }
                    };

                case ParticleSystemGradientMode.Gradient:
                    if (grad.gradient == null) return null;
                    GradientAlphaKey[] aKeys = grad.gradient.alphaKeys;
                    if (aKeys != null && aKeys.Length >= 2)
                    {
                        var direct = new List<float[]>(aKeys.Length + 2);
                        if (aKeys[0].time > 1e-4f)
                        {
                            direct.Add(new[] { 0f, grad.gradient.Evaluate(0f).a });
                        }
                        for (int i = 0; i < aKeys.Length; i++)
                        {
                            direct.Add(new[] { Mathf.Clamp01(aKeys[i].time), Mathf.Clamp01(aKeys[i].alpha) });
                        }
                        if (aKeys[aKeys.Length - 1].time < 1f - 1e-4f)
                        {
                            direct.Add(new[] { 1f, grad.gradient.Evaluate(1f).a });
                        }
                        return EnsureAtLeastTwoKeys(direct);
                    }
                    goto default;

                default:
                    var list = new List<float[]>(samples);
                    for (int i = 0; i < samples; i++)
                    {
                        float t = (float)i / (samples - 1);
                        list.Add(new[] { t, Mathf.Clamp01(grad.Evaluate(t).a) });
                    }
                    return SimplifyCollinearKeyframes(list);
            }
        }

        private static List<float[]> SimplifyCollinearKeyframes(List<float[]> keys)
        {
            if (keys == null || keys.Count <= 2) return EnsureAtLeastTwoKeys(keys);

            var kept = new List<float[]> { keys[0] };
            for (int i = 1; i < keys.Count - 1; i++)
            {
                float[] prev = kept[kept.Count - 1];
                float[] curr = keys[i];
                float[] next = keys[i + 1];

                float dt = next[0] - prev[0];
                float expected = dt > 1e-6f
                    ? prev[1] + (next[1] - prev[1]) * ((curr[0] - prev[0]) / dt)
                    : prev[1];

                if (Math.Abs(curr[1] - expected) > 1e-3f)
                {
                    kept.Add(curr);
                }
            }
            kept.Add(keys[keys.Count - 1]);
            return kept;
        }

        private static List<float[]> EnsureAtLeastTwoKeys(List<float[]> keys)
        {
            if (keys == null || keys.Count == 0) return null;
            if (keys.Count == 1)
            {
                return new List<float[]>
                {
                    new[] { 0f, keys[0][1] },
                    new[] { 1f, keys[0][1] }
                };
            }
            return keys;
        }

        private static bool IsConstantCurveNear(List<float[]> keys, float target)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (Math.Abs(keys[i][1] - target) > 1e-3f) return false;
            }
            return true;
        }

        private static float ExtractMinMaxScalar(ParticleSystem.MinMaxCurve curve, float fallback)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return curve.constant;
                case ParticleSystemCurveMode.TwoConstants:
                    return 0.5f * (curve.constantMin + curve.constantMax);
                case ParticleSystemCurveMode.Curve:
                    return curve.curve != null ? curve.curve.Evaluate(0f) * curve.curveMultiplier : fallback;
                case ParticleSystemCurveMode.TwoCurves:
                    float a = curve.curveMin != null ? curve.curveMin.Evaluate(0f) : fallback;
                    float b = curve.curveMax != null ? curve.curveMax.Evaluate(0f) : a;
                    return 0.5f * (a + b) * curve.curveMultiplier;
                default:
                    return fallback;
            }
        }

        private static OpenVfxRange ExtractMinMaxRange(ParticleSystem.MinMaxCurve curve, float fallback)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    return OpenVfxRange.Constant(curve.constant);
                case ParticleSystemCurveMode.TwoConstants:
                    return OpenVfxRange.Between(curve.constantMin, curve.constantMax);
                case ParticleSystemCurveMode.Curve:
                    float v = curve.curve != null ? curve.curve.Evaluate(0f) * curve.curveMultiplier : fallback;
                    return OpenVfxRange.Constant(v);
                case ParticleSystemCurveMode.TwoCurves:
                    float minV = curve.curveMin != null ? curve.curveMin.Evaluate(0f) * curve.curveMultiplier : fallback;
                    float maxV = curve.curveMax != null ? curve.curveMax.Evaluate(0f) * curve.curveMultiplier : minV;
                    return OpenVfxRange.Between(minV, maxV);
                default:
                    return OpenVfxRange.Constant(fallback);
            }
        }

        private static bool CheckMeshHasVertexAlphaFade(Mesh mesh)
        {
            var colors = new List<Color32>();
            mesh.GetColors(colors);
            if (colors.Count == 0) return false;
            for (int i = 0; i < colors.Count; i++)
            {
                if (colors[i].a < 250) return true;
            }
            return false;
        }

        private static string FindFirstMaterialProperty(Material mat, string[] candidates)
        {
            if (mat == null || candidates == null) return null;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && mat.HasProperty(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return null;
        }

        private static bool IsBuiltinUnityAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            return assetPath.IndexOf("unity default resources", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   assetPath.IndexOf("unity_builtin_extra", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string AllocateUniqueId(string rawName, string fallback, HashSet<string> used)
        {
            string baseId = OpenVfxSchemaConstants.SanitizeIdentifier(rawName, fallback);
            if (used.Add(baseId)) return baseId;

            int suffix = 2;
            while (true)
            {
                string candidate = $"{baseId}_{suffix}";
                if (candidate.Length > 64)
                {
                    candidate = baseId.Substring(0, Math.Max(1, 64 - suffix.ToString().Length - 1)) + "_" + suffix;
                }
                if (used.Add(candidate)) return candidate;
                suffix++;
            }
        }

        private static string InferCategory(string requested, string prefabName)
        {
            if (!string.IsNullOrWhiteSpace(requested))
            {
                return requested.Trim();
            }

            string lower = (prefabName ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("slash") || lower.Contains("sword")) return "slash";
            if (lower.Contains("shield")) return "shield";
            if (lower.Contains("beam") || lower.Contains("lightning") || lower.Contains("laser")) return "beam";
            if (lower.Contains("aura") || lower.Contains("circle") || lower.Contains("vortex")) return "aura";
            if (lower.Contains("fireball") || lower.Contains("bolt") || lower.Contains("proj")) return "projectile";
            if (lower.Contains("impact") || lower.Contains("meteor")) return "impact";
            if (lower.Contains("decal") || lower.Contains("crack")) return "decal";
            return "burst";
        }

        private static string NormalizeTextureRole(string slot)
        {
            switch ((slot ?? string.Empty).ToLowerInvariant())
            {
                case "main":
                case "noise":
                case "flow":
                case "dissolve":
                case "distort":
                case "mask":
                case "lut":
                case "normal":
                case "decal":
                case "sprite":
                    return slot.ToLowerInvariant();
                case "crack":
                    return "decal";
                default:
                    return "main";
            }
        }

        private static string MapWrapMode(TextureWrapMode mode)
        {
            switch (mode)
            {
                case TextureWrapMode.Clamp: return "clamp";
                case TextureWrapMode.Mirror:
                case TextureWrapMode.MirrorOnce: return "mirror";
                default: return "repeat";
            }
        }

        private static string MapFilterMode(FilterMode mode)
        {
            switch (mode)
            {
                case FilterMode.Point: return "point";
                case FilterMode.Trilinear: return "trilinear";
                default: return "bilinear";
            }
        }

        private static string MapAlignment(ParticleSystemRenderSpace alignment)
        {
            switch (alignment)
            {
                case ParticleSystemRenderSpace.World: return "world";
                case ParticleSystemRenderSpace.Local: return "local";
                case ParticleSystemRenderSpace.Velocity: return "velocity";
                default: return "view";
            }
        }

        private static string MapShapeType(ParticleSystemShapeType shapeType)
        {
            switch (shapeType)
            {
                case ParticleSystemShapeType.Sphere: return "sphere";
                case ParticleSystemShapeType.Hemisphere: return "hemisphere";
                case ParticleSystemShapeType.Cone:
                case ParticleSystemShapeType.ConeVolume: return "cone";
                case ParticleSystemShapeType.Box:
                case ParticleSystemShapeType.BoxShell:
                case ParticleSystemShapeType.BoxEdge: return "box";
                case ParticleSystemShapeType.Circle:
                case ParticleSystemShapeType.Donut: return "circle";
                case ParticleSystemShapeType.SingleSidedEdge: return "edge";
                case ParticleSystemShapeType.Mesh:
                case ParticleSystemShapeType.MeshRenderer: return "mesh";
                default: return "sphere";
            }
        }
    }
}
