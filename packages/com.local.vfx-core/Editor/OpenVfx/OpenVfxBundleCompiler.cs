using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Local.VfxCore.Editor.ParamTool;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Editor.OpenVfx
{
    public sealed class OpenVfxCompileOptions
    {
        /// <summary>
        /// Optional style profile override: anime_cel / ink_wash / cyber_glitch / stylized_pbr.
        /// </summary>
        public string StyleOverride { get; set; }

        /// <summary>
        /// Optional prefab name override (without .prefab extension).
        /// </summary>
        public string PrefabNameOverride { get; set; }

        /// <summary>
        /// Fixed deterministic seed assigned to compiled ParticleSystems (default: 1337).
        /// </summary>
        public uint DeterministicRandomSeed { get; set; } = 1337u;
    }

    public sealed class OpenVfxCompileResult
    {
        public string InputBundleDir { get; set; }
        public string OutputAssetDir { get; set; }
        public string OutputPrefabPath { get; set; }
        public string AppliedStyleProfile { get; set; }
        public OpenVfxSpec EffectiveSpec { get; set; }
        public List<string> ImportedTexturePaths { get; } = new List<string>();
        public List<string> ImportedMeshPaths { get; } = new List<string>();
        public List<string> CreatedMaterialPaths { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Compiles a declarative cross-engine .vfxbundle/ (vfx_spec.v1.json + meshes/*.obj + textures/*.png)
    /// into a self-contained Unity 6 Prefab, Materials, UNorm8 Meshes, and properly configured Textures.
    /// Enforces Unity 6 Shuriken iron rules: enableGPUInstancing=false, UV2+Custom1XYZW stream alignment,
    /// Local mesh alignment, UNorm8 vertex colors, and zero overwriting of external source assets.
    /// </summary>
    public static class OpenVfxBundleCompiler
    {
        public static OpenVfxCompileResult CompileBundle(
            string bundleDir,
            string outputAssetDir,
            OpenVfxCompileOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(bundleDir))
            {
                throw new ArgumentException("Input bundle directory cannot be empty.", nameof(bundleDir));
            }

            if (string.IsNullOrWhiteSpace(outputAssetDir))
            {
                throw new ArgumentException("Output Unity Assets/ directory cannot be empty.", nameof(outputAssetDir));
            }

            options = options ?? new OpenVfxCompileOptions();

            string fullBundleDir = ResolveBundleDirectory(bundleDir);
            string specPath = Path.Combine(fullBundleDir, OpenVfxSchemaConstants.SpecFileName);
            if (!File.Exists(specPath))
            {
                throw new FileNotFoundException($"Missing '{OpenVfxSchemaConstants.SpecFileName}' inside bundle '{fullBundleDir}'.", specPath);
            }

            string specJson = File.ReadAllText(specPath, Encoding.UTF8);
            OpenVfxSpec rawSpec = OpenVfxSpec.FromJsonString(specJson);

            string styleSuffix = string.Empty;
            OpenVfxSpec effectiveSpec;
            if (!string.IsNullOrWhiteSpace(options.StyleOverride))
            {
                string trimmedStyle = options.StyleOverride.Trim();
                effectiveSpec = OpenVfxStylePresets.ApplyStyleToSpec(rawSpec, trimmedStyle);
                styleSuffix = "_" + OpenVfxSchemaConstants.SanitizeIdentifier(effectiveSpec.StyleProfile, "style");
            }
            else
            {
                effectiveSpec = rawSpec.DeepClone();
            }

            string normalizedOutDir = NormalizeOutputAssetDir(outputAssetDir, effectiveSpec.Id);
            string texDir = normalizedOutDir + "/Textures";
            string meshDir = normalizedOutDir + "/Meshes";
            string matDir = normalizedOutDir + "/Materials";

            EnsureAssetFolder(normalizedOutDir);
            EnsureAssetFolder(texDir);
            EnsureAssetFolder(meshDir);
            EnsureAssetFolder(matDir);

            var result = new OpenVfxCompileResult
            {
                InputBundleDir = fullBundleDir,
                OutputAssetDir = normalizedOutDir,
                AppliedStyleProfile = effectiveSpec.StyleProfile,
                EffectiveSpec = effectiveSpec
            };

            // 1. Import & configure Textures
            var texturesById = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            for (int i = 0; i < effectiveSpec.Assets.Textures.Count; i++)
            {
                OpenVfxTextureAsset texAsset = effectiveSpec.Assets.Textures[i];
                Texture2D loadedTex = ImportBundleTexture(fullBundleDir, texAsset, texDir, result);
                if (loadedTex != null && !string.IsNullOrEmpty(texAsset.Id))
                {
                    texturesById[texAsset.Id] = loadedTex;
                }
            }

            // 2. Import / decode Meshes as UNorm8-compatible Unity Mesh assets
            var meshesById = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            for (int i = 0; i < effectiveSpec.Assets.Meshes.Count; i++)
            {
                OpenVfxMeshAsset meshAsset = effectiveSpec.Assets.Meshes[i];
                Mesh loadedMesh = ImportBundleMesh(fullBundleDir, meshAsset, meshDir, result);
                if (loadedMesh != null && !string.IsNullOrEmpty(meshAsset.Id))
                {
                    meshesById[meshAsset.Id] = loadedMesh;
                }
            }

            // Determine which materials need Custom1 streams based on layers referencing them
            var materialsNeedingCustomStreams = CollectMaterialsNeedingCustomStreams(effectiveSpec);

            // 3. Build Materials
            var materialsById = new Dictionary<string, Material>(StringComparer.Ordinal);
            var materialSpecsById = new Dictionary<string, OpenVfxMaterialSpec>(StringComparer.Ordinal);
            var materialContractsById = new Dictionary<string, OpenVfxShaderContractInfo>(StringComparer.Ordinal);
            for (int i = 0; i < effectiveSpec.Materials.Count; i++)
            {
                OpenVfxMaterialSpec matSpec = effectiveSpec.Materials[i];
                bool forceCustomStreams = materialsNeedingCustomStreams.Contains(matSpec.Id);
                Material mat = BuildMaterial(
                    matSpec,
                    effectiveSpec.EngineHints,
                    texturesById,
                    matDir,
                    styleSuffix,
                    forceCustomStreams,
                    result,
                    out OpenVfxShaderContractInfo contractInfo);

                if (mat != null && !string.IsNullOrEmpty(matSpec.Id))
                {
                    materialsById[matSpec.Id] = mat;
                    materialSpecsById[matSpec.Id] = matSpec;
                    materialContractsById[matSpec.Id] = contractInfo;
                }
            }

            // 4. Assemble GameObject hierarchy and save Prefab
            string prefabStem = !string.IsNullOrWhiteSpace(options.PrefabNameOverride)
                ? OpenVfxSchemaConstants.SanitizeIdentifier(options.PrefabNameOverride, effectiveSpec.Id)
                : OpenVfxSchemaConstants.SanitizeIdentifier(effectiveSpec.Id, "fx_compiled") + styleSuffix;

            string prefabAssetPath = $"{normalizedOutDir}/{prefabStem}.prefab";
            var root = new GameObject(prefabStem);
            Mesh cachedUnitCube = null;

            try
            {
                // Attach & configure VfxImpactFrameDriver when engineHints.unity.impactFrame is enabled
                ConfigureImpactFrameDriver(root, effectiveSpec.EngineHints?.Unity?.ImpactFrame, result);

                for (int i = 0; i < effectiveSpec.Layers.Count; i++)
                {
                    OpenVfxLayerSpec layer = effectiveSpec.Layers[i];
                    BuildLayerObject(
                        root.transform,
                        layer,
                        effectiveSpec,
                        meshesById,
                        materialsById,
                        materialSpecsById,
                        materialContractsById,
                        meshDir,
                        options.DeterministicRandomSeed,
                        ref cachedUnitCube,
                        result);
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabAssetPath);
                if (saved == null)
                {
                    throw new InvalidOperationException($"PrefabUtility.SaveAsPrefabAsset failed for '{prefabAssetPath}'.");
                }

                result.OutputPrefabPath = prefabAssetPath;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return result;
        }

        private static Texture2D ImportBundleTexture(
            string bundleDir,
            OpenVfxTextureAsset texAsset,
            string texAssetDir,
            OpenVfxCompileResult result)
        {
            if (texAsset == null || string.IsNullOrWhiteSpace(texAsset.Path)) return null;

            string srcPath = ResolveSafeBundleRelativePath(bundleDir, texAsset.Path);
            if (!File.Exists(srcPath))
            {
                result.Warnings.Add($"Texture file missing in bundle: '{texAsset.Path}' (id={texAsset.Id}).");
                return null;
            }

            string fileName = OpenVfxSchemaConstants.SanitizeIdentifier(texAsset.Id, Path.GetFileNameWithoutExtension(srcPath)) + ".png";
            string dstAssetPath = $"{texAssetDir}/{fileName}";
            string dstDiskPath = Path.GetFullPath(dstAssetPath);

            string dstDirDisk = Path.GetDirectoryName(dstDiskPath);
            if (!string.IsNullOrEmpty(dstDirDisk) && !Directory.Exists(dstDirDisk))
            {
                Directory.CreateDirectory(dstDirDisk);
            }

            // Copy only if distinct physical path (prevents self-copy IO error and never touches external source)
            if (!string.Equals(Path.GetFullPath(srcPath), dstDiskPath, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(srcPath, dstDiskPath, true);
            }

            AssetDatabase.ImportAsset(dstAssetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(dstAssetPath) as TextureImporter;
            if (importer != null)
            {
                bool isLut = string.Equals(texAsset.Role, "lut", StringComparison.OrdinalIgnoreCase);
                bool isDistort = string.Equals(texAsset.Role, "distort", StringComparison.OrdinalIgnoreCase);
                bool isNormal = string.Equals(texAsset.Role, "normal", StringComparison.OrdinalIgnoreCase);

                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !string.Equals(texAsset.ColorSpace, "linear", StringComparison.OrdinalIgnoreCase);
                importer.wrapMode = ParseWrapMode(texAsset.Wrap, isLut ? TextureWrapMode.Clamp : TextureWrapMode.Repeat);
                importer.filterMode = ParseFilterMode(texAsset.Filter);
                importer.mipmapEnabled = isLut ? false : (texAsset.Mipmaps ?? true);

                if (isLut || isDistort)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                }
                else
                {
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                }

                if (texAsset.AlphaIsTransparency.HasValue)
                {
                    importer.alphaIsTransparency = texAsset.AlphaIsTransparency.Value;
                }
                else if (texAsset.Role == "main" || texAsset.Role == "mask" || texAsset.Role == "sprite")
                {
                    importer.alphaIsTransparency = true;
                }

                importer.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dstAssetPath);
            if (tex != null)
            {
                result.ImportedTexturePaths.Add(dstAssetPath);
            }
            return tex;
        }

        private static Mesh ImportBundleMesh(
            string bundleDir,
            OpenVfxMeshAsset meshAsset,
            string meshAssetDir,
            OpenVfxCompileResult result)
        {
            if (meshAsset == null || string.IsNullOrWhiteSpace(meshAsset.Path)) return null;

            string srcPath = ResolveSafeBundleRelativePath(bundleDir, meshAsset.Path);
            string meshId = OpenVfxSchemaConstants.SanitizeIdentifier(meshAsset.Id, Path.GetFileNameWithoutExtension(meshAsset.Path));
            string targetMeshAssetPath = $"{meshAssetDir}/{meshId}.asset";

            if (string.Equals(meshAsset.Format, "glb", StringComparison.OrdinalIgnoreCase))
            {
                // Fallback to sibling .obj if provided alongside .glb
                string siblingObj = Path.ChangeExtension(srcPath, ".obj");
                if (File.Exists(siblingObj))
                {
                    result.Warnings.Add($"Mesh '{meshAsset.Id}' declared .glb; using sibling Wavefront OBJ '{Path.GetFileName(siblingObj)}' for zero-dependency import.");
                    srcPath = siblingObj;
                }
                else
                {
                    result.Warnings.Add($"Mesh '{meshAsset.Id}' uses .glb without sibling .obj ('{meshAsset.Path}'); skipped direct OBJ decode.");
                    return null;
                }
            }

            if (!File.Exists(srcPath))
            {
                result.Warnings.Add($"Mesh file missing in bundle: '{meshAsset.Path}' (id={meshAsset.Id}).");
                return null;
            }

            // Copy .obj into Assets/<outDir>/Meshes/ as reference and decode directly into UNorm8 Mesh .asset
            string existingUnityObjPath = TryToUnityAssetPath(srcPath);
            Mesh unityMesh = OpenVfxObjCodec.LoadOrImportObjMesh(
                srcPath,
                targetMeshAssetPath,
                meshAsset.CoordSpace,
                existingUnityObjPath);

            if (unityMesh != null)
            {
                result.ImportedMeshPaths.Add(targetMeshAssetPath);
            }
            return unityMesh;
        }

        private static Material BuildMaterial(
            OpenVfxMaterialSpec matSpec,
            OpenVfxEngineHints hints,
            Dictionary<string, Texture2D> texturesById,
            string matAssetDir,
            string styleSuffix,
            bool forceCustomStreams,
            OpenVfxCompileResult result,
            out OpenVfxShaderContractInfo contractInfo)
        {
            OpenVfxShaderRegistry.TryGetByContract(matSpec.ShaderContract, out contractInfo);
            if (contractInfo == null)
            {
                result.Warnings.Add($"Unknown shaderContract '{matSpec.ShaderContract}' on material '{matSpec.Id}'; falling back to 'flow_dissolve'.");
                OpenVfxShaderRegistry.TryGetByContract(OpenVfxSchemaConstants.ContractFlowDissolve, out contractInfo);
            }

            string targetShaderName = OpenVfxShaderRegistry.ResolveUnityShaderName(contractInfo.ContractId, hints);
            Shader shader = Shader.Find(targetShaderName);
            if (shader == null && !string.IsNullOrEmpty(contractInfo.FallbackUnityShaderName))
            {
                result.Warnings.Add($"Shader '{targetShaderName}' not found; falling back to '{contractInfo.FallbackUnityShaderName}' for material '{matSpec.Id}'.");
                shader = Shader.Find(contractInfo.FallbackUnityShaderName);
            }
            if (shader == null)
            {
                result.Warnings.Add($"Shader '{targetShaderName}' and fallback not found; falling back to 'Universal Render Pipeline/Unlit' for material '{matSpec.Id}'.");
                shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            }

            if (shader == null)
            {
                throw new InvalidOperationException($"Unable to resolve any Unity Shader for material '{matSpec.Id}' (contract='{matSpec.ShaderContract}').");
            }

            string matFileName = OpenVfxSchemaConstants.SanitizeIdentifier(matSpec.Id, "mat") + styleSuffix + ".mat";
            string matAssetPath = $"{matAssetDir}/{matFileName}";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(shader);
            }
            else
            {
                // Reset to shader defaults cleanly so stale properties/keywords never leak across recompiles
                var fresh = new Material(shader);
                try
                {
                    mat.shader = shader;
                    mat.CopyPropertiesFromMaterial(fresh);
                    mat.shaderKeywords = Array.Empty<string>();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(fresh);
                }
            }

            // 1. Render states: Blend & Cull
            ApplyBlendAndCull(mat, matSpec, contractInfo);

            // 2. Primary color tint & emission intensity
            if (matSpec.ColorTint != null && matSpec.ColorTint.Length == 4)
            {
                Color tint = new Color(matSpec.ColorTint[0], matSpec.ColorTint[1], matSpec.ColorTint[2], matSpec.ColorTint[3]);
                ApplyFirstMatchingColor(mat, contractInfo.PrimaryColorProperties, tint);
            }

            if (matSpec.EmissionIntensity.HasValue)
            {
                ApplyFirstMatchingFloat(mat, contractInfo.EmissionProperties, matSpec.EmissionIntensity.Value);
            }

            // 3. Semantic texture slots & automatic feature keywords
            if (contractInfo.TextureSlots != null)
            {
                for (int i = 0; i < contractInfo.TextureSlots.Length; i++)
                {
                    OpenVfxTextureSlotBinding slot = contractInfo.TextureSlots[i];
                    if (matSpec.Textures.TryGetValue(slot.SemanticSlot, out string texId) &&
                        texturesById.TryGetValue(texId, out Texture2D tex))
                    {
                        string prop = FindFirstProperty(mat, slot.UnityPropertyCandidates);
                        if (!string.IsNullOrEmpty(prop))
                        {
                            mat.SetTexture(prop, tex);

                            // Apply optional <slot>TilingOffset param
                            string toKey = slot.SemanticSlot + "TilingOffset";
                            if (matSpec.Params.TryGetValue(toKey, out JsonValue toVal))
                            {
                                float[] st = OpenVfxJsonHelpers.JsonToFloatArray(toVal, 4);
                                if (st != null)
                                {
                                    mat.SetTextureScale(prop, new Vector2(st[0], st[1]));
                                    mat.SetTextureOffset(prop, new Vector2(st[2], st[3]));
                                }
                            }
                        }

                        if (!string.IsNullOrEmpty(slot.ToggleProperty) && mat.HasProperty(slot.ToggleProperty))
                        {
                            mat.SetFloat(slot.ToggleProperty, 1f);
                        }
                        if (!string.IsNullOrEmpty(slot.Keyword))
                        {
                            mat.EnableKeyword(slot.Keyword);
                        }
                    }
                    else
                    {
                        // Disable optional feature toggle if texture slot was not provided (unless explicitly turned on later via params)
                        if (!string.IsNullOrEmpty(slot.ToggleProperty) && mat.HasProperty(slot.ToggleProperty))
                        {
                            mat.SetFloat(slot.ToggleProperty, 0f);
                        }
                        if (!string.IsNullOrEmpty(slot.Keyword))
                        {
                            mat.DisableKeyword(slot.Keyword);
                        }
                    }
                }
            }

            // 4. Semantic parameters & raw Unity _Property passthrough
            var bindingMap = new Dictionary<string, OpenVfxParamBinding>(StringComparer.OrdinalIgnoreCase);
            if (contractInfo.ParamBindings != null)
            {
                for (int i = 0; i < contractInfo.ParamBindings.Length; i++)
                {
                    bindingMap[contractInfo.ParamBindings[i].SemanticName] = contractInfo.ParamBindings[i];
                }
            }

            foreach (var kv in matSpec.Params)
            {
                if (kv.Key.EndsWith("TilingOffset", StringComparison.Ordinal)) continue;

                if (string.Equals(kv.Key, "zWrite", StringComparison.OrdinalIgnoreCase))
                {
                    if (mat.HasProperty("_ZWrite"))
                    {
                        float zw = kv.Value.Kind == JsonValueKind.Bool ? (kv.Value.BoolValue ? 1f : 0f) : kv.Value.AsFloat(0f);
                        mat.SetFloat("_ZWrite", zw);
                    }
                    continue;
                }

                if (string.Equals(kv.Key, "renderQueue", StringComparison.OrdinalIgnoreCase))
                {
                    mat.renderQueue = kv.Value.AsInt(mat.renderQueue);
                    continue;
                }

                if (bindingMap.TryGetValue(kv.Key, out OpenVfxParamBinding binding))
                {
                    string prop = FindFirstProperty(mat, binding.UnityPropertyCandidates);
                    if (!string.IsNullOrEmpty(prop))
                    {
                        ApplyJsonParamToMaterial(mat, prop, kv.Value, binding.KeywordWhenTrue);
                    }
                }
                else if (kv.Key.StartsWith("_", StringComparison.Ordinal) && mat.HasProperty(kv.Key))
                {
                    ApplyJsonParamToMaterial(mat, kv.Key, kv.Value, null);
                }
            }

            // 5. Custom1 streams toggle
            bool enableCustomStreams = forceCustomStreams || (matSpec.UseCustomStreams ?? false);
            if (mat.HasProperty("_UseCustomStreams"))
            {
                mat.SetFloat("_UseCustomStreams", enableCustomStreams ? 1f : 0f);
            }
            if (enableCustomStreams)
            {
                mat.EnableKeyword("_USE_CUSTOM_STREAMS");
            }
            else
            {
                mat.DisableKeyword("_USE_CUSTOM_STREAMS");
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, matAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            result.CreatedMaterialPaths.Add(matAssetPath);
            return mat;
        }

        private static void BuildLayerObject(
            Transform parent,
            OpenVfxLayerSpec layer,
            OpenVfxSpec spec,
            Dictionary<string, Mesh> meshesById,
            Dictionary<string, Material> materialsById,
            Dictionary<string, OpenVfxMaterialSpec> materialSpecsById,
            Dictionary<string, OpenVfxShaderContractInfo> materialContractsById,
            string meshAssetDir,
            uint seed,
            ref Mesh cachedUnitCube,
            OpenVfxCompileResult result)
        {
            string goName = string.IsNullOrWhiteSpace(layer.Id) ? "Layer" : layer.Id;
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);

            ApplyTransform(go.transform, layer.Transform);
            if (layer.Enabled.HasValue)
            {
                go.SetActive(layer.Enabled.Value);
            }

            Mesh resolvedMesh = !string.IsNullOrEmpty(layer.MeshId) && meshesById.TryGetValue(layer.MeshId, out Mesh m) ? m : null;
            Material resolvedMat = !string.IsNullOrEmpty(layer.MaterialId) && materialsById.TryGetValue(layer.MaterialId, out Material mat) ? mat : null;
            OpenVfxMaterialSpec resolvedMatSpec = !string.IsNullOrEmpty(layer.MaterialId) && materialSpecsById.TryGetValue(layer.MaterialId, out var ms) ? ms : null;
            OpenVfxShaderContractInfo contractInfo = !string.IsNullOrEmpty(layer.MaterialId) && materialContractsById.TryGetValue(layer.MaterialId, out var ci) ? ci : null;

            OpenVfxLayerRenderOverrideHint layerOverride = null;
            if (spec.EngineHints?.Unity?.LayerRenderOverrides != null && !string.IsNullOrEmpty(layer.Id))
            {
                spec.EngineHints.Unity.LayerRenderOverrides.TryGetValue(layer.Id, out layerOverride);
            }

            string role = (layer.Role ?? "mesh_emitter").ToLowerInvariant();
            switch (role)
            {
                case "point_light":
                    ConfigurePointLight(go, layer.Light);
                    break;

                case "static_mesh":
                {
                    bool hasDynamicBehavior = resolvedMesh != null && (
                        (layer.Curves != null && layer.Curves.Count > 0) ||
                        (layer.Timing != null && (layer.Timing.Delay > 0.0001f || (layer.Timing.Lifetime != null && layer.Timing.Lifetime.Max > 0.001f))) ||
                        (layerOverride != null && layerOverride.StartDelay.HasValue && layerOverride.StartDelay.Value > 0.0001f));

                    if (hasDynamicBehavior)
                    {
                        ConfigureParticleLayer(go, layer, spec, resolvedMesh, resolvedMat, contractInfo, layerOverride, role, seed, isStaticMeshAnimated: true, result);
                    }
                    else
                    {
                        ConfigureStaticMesh(go, layer, spec, resolvedMesh, resolvedMat, resolvedMatSpec, layerOverride, isDecal: false, decalSpec: null, meshAssetDir, ref cachedUnitCube, result);
                    }
                    break;
                }

                case "decal_projector":
                    ConfigureStaticMesh(go, layer, spec, resolvedMesh, resolvedMat, resolvedMatSpec, layerOverride, isDecal: true, decalSpec: layer.Decal, meshAssetDir, ref cachedUnitCube, result);
                    break;

                case "mesh_emitter":
                case "billboard_emitter":
                case "ribbon_trail":
                case "distortion_shell":
                case "gpu_swarm":
                case "sprite_2d":
                default:
                    ConfigureParticleLayer(go, layer, spec, resolvedMesh, resolvedMat, contractInfo, layerOverride, role, seed, isStaticMeshAnimated: false, result);
                    break;
            }
        }

        private static void ConfigureImpactFrameDriver(
            GameObject root,
            OpenVfxImpactFrameHint impactHint,
            OpenVfxCompileResult result)
        {
            if (root == null || impactHint == null || !impactHint.Enabled)
            {
                return;
            }

            string styleStr = (impactHint.Style ?? "None").Trim();
            if (string.IsNullOrEmpty(styleStr) || string.Equals(styleStr, "None", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Type driverType = FindRuntimeType("Local.VfxCore.Runtime.Impact.VfxImpactFrameDriver");
            if (driverType == null)
            {
                result.Warnings.Add("Could not locate runtime type Local.VfxCore.Runtime.Impact.VfxImpactFrameDriver; skipped impactFrame mount.");
                return;
            }

            Type styleEnumType = FindRuntimeType("Local.VfxCore.Runtime.Impact.VfxImpactStyle");
            if (styleEnumType == null)
            {
                result.Warnings.Add("Could not locate runtime enum Local.VfxCore.Runtime.Impact.VfxImpactStyle; skipped impactFrame mount.");
                return;
            }

            object parsedStyle;
            try
            {
                parsedStyle = Enum.Parse(styleEnumType, styleStr, ignoreCase: true);
            }
            catch
            {
                result.Warnings.Add($"Unknown VfxImpactStyle '{styleStr}'; defaulting to InvertedMonoFlash.");
                parsedStyle = Enum.ToObject(styleEnumType, 0);
            }

            Component driver = root.AddComponent(driverType);
            MethodInfo configure = driverType.GetMethod(
                "Configure",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[] { typeof(float), typeof(float), styleEnumType, typeof(float), typeof(float), typeof(float) },
                null);

            if (configure != null)
            {
                configure.Invoke(driver, new object[]
                {
                    Mathf.Max(0f, impactHint.TriggerDelay),
                    Mathf.Clamp(impactHint.FlashDuration, 0.016f, 0.25f),
                    parsedStyle,
                    Mathf.Clamp01(impactHint.FlashIntensity),
                    Mathf.Max(0f, impactHint.ShakeAmplitude),
                    Mathf.Max(0f, impactHint.ShakeDuration)
                });
            }

            Type overlayEnumType = FindRuntimeType("Local.VfxCore.Runtime.Impact.VfxImpactOverlayMode");
            PropertyInfo overlayProp = driverType.GetProperty("OverlayMode", BindingFlags.Instance | BindingFlags.Public);
            if (overlayEnumType != null && overlayProp != null && overlayProp.CanWrite)
            {
                overlayProp.SetValue(driver, Enum.ToObject(overlayEnumType, 0)); // CameraSpaceQuad
            }

            PropertyInfo allowProp = driverType.GetProperty("AllowScreenEffects", BindingFlags.Instance | BindingFlags.Public);
            if (allowProp != null && allowProp.CanWrite)
            {
                allowProp.SetValue(driver, true);
            }
        }

        private static Type FindRuntimeType(string fullTypeName)
        {
            Type direct = Type.GetType(fullTypeName + ", Local.VfxCore.Runtime", throwOnError: false);
            if (direct != null) return direct;

            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type found = assemblies[i].GetType(fullTypeName, throwOnError: false);
                if (found != null) return found;
            }
            return null;
        }

        private static void ConfigurePointLight(GameObject go, OpenVfxLightSpec lightSpec)
        {
            Light lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.shadows = LightShadows.None;

            if (lightSpec != null)
            {
                float[] c = lightSpec.Color;
                lt.color = c != null && c.Length >= 3
                    ? new Color(c[0], c[1], c[2], c.Length >= 4 ? c[3] : 1f)
                    : Color.white;
                lt.intensity = Math.Max(0f, lightSpec.Intensity);
                lt.range = Math.Max(0.1f, lightSpec.Range);
            }
            else
            {
                lt.color = Color.white;
                lt.intensity = 2.0f;
                lt.range = 6.0f;
            }
        }

        private static void ConfigureStaticMesh(
            GameObject go,
            OpenVfxLayerSpec layer,
            OpenVfxSpec spec,
            Mesh mesh,
            Material mat,
            OpenVfxMaterialSpec matSpec,
            OpenVfxLayerRenderOverrideHint layerOverride,
            bool isDecal,
            OpenVfxDecalSpec decalSpec,
            string meshAssetDir,
            ref Mesh cachedUnitCube,
            OpenVfxCompileResult result)
        {
            if (isDecal && mesh == null)
            {
                if (cachedUnitCube == null)
                {
                    string cubePath = $"{meshAssetDir}/OpenVfx_UnitCube.asset";
                    Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(cubePath);
                    if (existing != null)
                    {
                        cachedUnitCube = existing;
                    }
                    else
                    {
                        Mesh created = OpenVfxObjCodec.CreateUnitCubeData("OpenVfx_UnitCube").ToUnityMesh();
                        AssetDatabase.CreateAsset(created, cubePath);
                        cachedUnitCube = created;
                    }
                }
                mesh = cachedUnitCube;
            }

            if (isDecal)
            {
                float[] targetScale = (layerOverride != null && layerOverride.DecalScale != null && layerOverride.DecalScale.Length == 3)
                    ? layerOverride.DecalScale
                    : (decalSpec != null && decalSpec.Size != null && decalSpec.Size.Length == 3 ? decalSpec.Size : null);

                if (targetScale != null)
                {
                    go.transform.localScale = new Vector3(targetScale[0], targetScale[1], targetScale[2]);
                }
            }

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (isDecal)
            {
                Type decalDriverType = FindRuntimeType("Local.VfxCore.Runtime.VfxGroundDecalDriver");
                if (decalDriverType != null)
                {
                    Component drv = go.AddComponent(decalDriverType);
                    float lifetime = layer.Timing != null && layer.Timing.Lifetime != null && layer.Timing.Lifetime.Max > 0.1f
                        ? layer.Timing.Lifetime.Max
                        : (spec.Timing != null && spec.Timing.Duration > 0.1f ? spec.Timing.Duration : 2.4f);
                    float delay = layerOverride != null && layerOverride.StartDelay.HasValue
                        ? Math.Max(0f, layerOverride.StartDelay.Value)
                        : (layer.Timing != null ? Math.Max(0f, layer.Timing.Delay) : 0f);
                    float peakEmissive = matSpec != null && matSpec.EmissionIntensity.HasValue
                        ? Math.Max(0f, matSpec.EmissionIntensity.Value)
                        : 3.4f;
                    float cooledEmissive = Mathf.Clamp(peakEmissive * 0.16f, 0.25f, peakEmissive);
                    float fadeDur = decalSpec != null && decalSpec.FadeDuration.HasValue ? decalSpec.FadeDuration.Value : -1f;

                    MethodInfo cfg = decalDriverType.GetMethod(
                        "Configure",
                        BindingFlags.Instance | BindingFlags.Public,
                        null,
                        new[] { typeof(float), typeof(float), typeof(float), typeof(float), typeof(float) },
                        null);
                    cfg?.Invoke(drv, new object[] { lifetime, peakEmissive, cooledEmissive, delay, fadeDur });
                }
                else
                {
                    result.Warnings.Add($"Could not locate Local.VfxCore.Runtime.VfxGroundDecalDriver for decal layer '{layer.Id}'.");
                }
            }
        }

        private static void ConfigureParticleLayer(
            GameObject go,
            OpenVfxLayerSpec layer,
            OpenVfxSpec spec,
            Mesh resolvedMesh,
            Material resolvedMat,
            OpenVfxShaderContractInfo contractInfo,
            OpenVfxLayerRenderOverrideHint layerOverride,
            string role,
            uint seed,
            bool isStaticMeshAnimated,
            OpenVfxCompileResult result)
        {
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();

            ps.useAutoRandomSeed = false;
            ps.randomSeed = seed;

            // Resolve effective render mode first so rotation & alignment rules match Mesh vs Billboard accurately
            string overrideMode = layerOverride != null && !string.IsNullOrWhiteSpace(layerOverride.RenderMode)
                ? layerOverride.RenderMode.Trim().ToLowerInvariant()
                : null;

            bool useMeshMode;
            ParticleSystemRenderMode resolvedRenderMode;
            if (!string.IsNullOrEmpty(overrideMode))
            {
                switch (overrideMode)
                {
                    case "mesh":
                        useMeshMode = resolvedMesh != null;
                        resolvedRenderMode = useMeshMode ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
                        break;
                    case "stretched_billboard":
                    case "stretch":
                    case "stretched":
                        useMeshMode = false;
                        resolvedRenderMode = ParticleSystemRenderMode.Stretch;
                        break;
                    case "horizontal_billboard":
                    case "horizontal":
                        useMeshMode = false;
                        resolvedRenderMode = ParticleSystemRenderMode.HorizontalBillboard;
                        break;
                    case "vertical_billboard":
                    case "vertical":
                        useMeshMode = false;
                        resolvedRenderMode = ParticleSystemRenderMode.VerticalBillboard;
                        break;
                    case "none":
                        useMeshMode = false;
                        resolvedRenderMode = ParticleSystemRenderMode.None;
                        break;
                    case "billboard":
                    default:
                        useMeshMode = false;
                        resolvedRenderMode = ParticleSystemRenderMode.Billboard;
                        break;
                }
            }
            else
            {
                useMeshMode = (role == "mesh_emitter" || role == "distortion_shell" || role == "static_mesh" || resolvedMesh != null) && resolvedMesh != null;
                resolvedRenderMode = useMeshMode ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
            }

            // Main module
            var main = ps.main;
            float specDuration = spec.Timing != null && spec.Timing.Duration > 0.05f ? spec.Timing.Duration : 2.0f;
            float layerDuration = layer.Timing != null && layer.Timing.Duration.HasValue && layer.Timing.Duration.Value > 0.01f
                ? layer.Timing.Duration.Value
                : specDuration;
            main.duration = layerDuration;
            main.loop = spec.Timing != null && spec.Timing.Loop;
            main.prewarm = main.loop && spec.Timing != null && spec.Timing.Warmup > 0f;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            float effectiveDelay = layerOverride != null && layerOverride.StartDelay.HasValue
                ? Math.Max(0f, layerOverride.StartDelay.Value)
                : (layer.Timing != null ? Math.Max(0f, layer.Timing.Delay) : 0f);
            main.startDelay = new ParticleSystem.MinMaxCurve(effectiveDelay);

            main.startLifetime = ToMinMaxCurve(layer.Timing != null ? layer.Timing.Lifetime : null, specDuration);
            main.startSpeed = isStaticMeshAnimated
                ? new ParticleSystem.MinMaxCurve(0f)
                : ToMinMaxCurve(layer.Motion != null ? layer.Motion.Speed : null, 0f);
            main.startSize = isStaticMeshAnimated
                ? new ParticleSystem.MinMaxCurve(1f)
                : ToMinMaxCurve(layer.Motion != null ? layer.Motion.StartSize : null, 1.0f);

            // 3D vs 2D Start Rotation (Mesh particles default to Y-axis spin to prevent sideways tipping)
            if (layerOverride != null && layerOverride.StartRotation3D != null && layerOverride.StartRotation3D.Length == 3)
            {
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(layerOverride.StartRotation3D[0] * Mathf.Deg2Rad);
                main.startRotationY = new ParticleSystem.MinMaxCurve(layerOverride.StartRotation3D[1] * Mathf.Deg2Rad);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(layerOverride.StartRotation3D[2] * Mathf.Deg2Rad);
            }
            else if (layer.Motion != null && layer.Motion.StartRotation != null)
            {
                if (useMeshMode)
                {
                    main.startRotation3D = true;
                    main.startRotationX = new ParticleSystem.MinMaxCurve(0f);
                    main.startRotationY = ToMinMaxCurveRadians(layer.Motion.StartRotation);
                    main.startRotationZ = new ParticleSystem.MinMaxCurve(0f);
                }
                else
                {
                    main.startRotation = ToMinMaxCurveRadians(layer.Motion.StartRotation);
                }
            }

            float effectiveGravity = layerOverride != null && layerOverride.GravityModifier.HasValue
                ? layerOverride.GravityModifier.Value
                : (layer.Motion != null && layer.Motion.Gravity.HasValue ? layer.Motion.Gravity.Value : 0f);
            main.gravityModifier = new ParticleSystem.MinMaxCurve(effectiveGravity);

            main.maxParticles = isStaticMeshAnimated
                ? 2
                : (layer.Emission != null && layer.Emission.MaxParticles.HasValue
                    ? Math.Max(1, layer.Emission.MaxParticles.Value)
                    : 128);

            bool useWorldSim = !isStaticMeshAnimated &&
                               layer.Motion != null &&
                               string.Equals(layer.Motion.SimulationSpace, "world", StringComparison.OrdinalIgnoreCase);
            main.simulationSpace = useWorldSim ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;

            // Emission module
            var emission = ps.emission;
            emission.enabled = true;
            if (!isStaticMeshAnimated && layer.Emission != null)
            {
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(layer.Emission.RateOverTime ?? 0f);
                if (layer.Emission.RateOverDistance.HasValue)
                {
                    emission.rateOverDistance = new ParticleSystem.MinMaxCurve(layer.Emission.RateOverDistance.Value);
                }

                var bursts = new List<ParticleSystem.Burst>();
                if (layer.Emission.Bursts != null && layer.Emission.Bursts.Count > 0)
                {
                    for (int i = 0; i < layer.Emission.Bursts.Count; i++)
                    {
                        OpenVfxBurstSpec b = layer.Emission.Bursts[i];
                        var ub = new ParticleSystem.Burst(Math.Max(0f, b.Time), (short)Math.Min(short.MaxValue, Math.Max(1, b.Count)));
                        if (b.Cycles.HasValue && b.Cycles.Value > 1)
                        {
                            ub.cycleCount = b.Cycles.Value;
                            ub.repeatInterval = Math.Max(0.01f, b.Interval ?? 0.1f);
                        }
                        bursts.Add(ub);
                    }
                }
                else if (layer.Emission.BurstCount.HasValue && layer.Emission.BurstCount.Value > 0)
                {
                    bursts.Add(new ParticleSystem.Burst(0f, (short)Math.Min(short.MaxValue, layer.Emission.BurstCount.Value)));
                }

                if (bursts.Count > 0)
                {
                    emission.SetBursts(bursts.ToArray());
                }
            }
            else
            {
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            }

            // Shape module (align Unity's +Z Cone/Hemisphere/Circle shapes to Y-up unless overridden)
            var shape = ps.shape;
            if (!isStaticMeshAnimated && layer.Motion != null && !string.IsNullOrEmpty(layer.Motion.Shape) &&
                !string.Equals(layer.Motion.Shape, "point", StringComparison.OrdinalIgnoreCase))
            {
                shape.enabled = true;
                ParticleSystemShapeType shapeType = ParseShapeType(layer.Motion.Shape);
                shape.shapeType = shapeType;
                if (layer.Motion.ShapeRadius.HasValue) shape.radius = Math.Max(0.001f, layer.Motion.ShapeRadius.Value);
                if (layer.Motion.ShapeAngle.HasValue) shape.angle = Mathf.Clamp(layer.Motion.ShapeAngle.Value, 0f, 180f);

                if (layerOverride != null && layerOverride.ShapeRotation != null && layerOverride.ShapeRotation.Length == 3)
                {
                    shape.rotation = new Vector3(layerOverride.ShapeRotation[0], layerOverride.ShapeRotation[1], layerOverride.ShapeRotation[2]);
                }
                else if (shapeType == ParticleSystemShapeType.Cone ||
                         shapeType == ParticleSystemShapeType.Hemisphere ||
                         shapeType == ParticleSystemShapeType.Circle)
                {
                    shape.rotation = new Vector3(-90f, 0f, 0f);
                }
            }
            else
            {
                shape.enabled = false;
            }

            // Rotation Over Lifetime (separateAxes=true on 3D Mesh particles to prevent sideways tipping)
            if (layerOverride != null && layerOverride.AngularVelocity3D != null && layerOverride.AngularVelocity3D.Length == 3)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(layerOverride.AngularVelocity3D[0] * Mathf.Deg2Rad);
                rot.y = new ParticleSystem.MinMaxCurve(layerOverride.AngularVelocity3D[1] * Mathf.Deg2Rad);
                rot.z = new ParticleSystem.MinMaxCurve(layerOverride.AngularVelocity3D[2] * Mathf.Deg2Rad);
            }
            else if (layer.Motion != null && layer.Motion.AngularVelocity != null)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                string rotAxes = layerOverride != null && !string.IsNullOrWhiteSpace(layerOverride.RotationAxes)
                    ? layerOverride.RotationAxes.Trim().ToLowerInvariant()
                    : (useMeshMode ? "y" : "z");

                bool wantSeparate = (layerOverride != null && layerOverride.SeparateRotationAxes.HasValue)
                    ? layerOverride.SeparateRotationAxes.Value
                    : (useMeshMode || rotAxes != "z");

                if (wantSeparate)
                {
                    rot.separateAxes = true;
                    ParticleSystem.MinMaxCurve angCurve = ToMinMaxCurveRadians(layer.Motion.AngularVelocity);
                    ParticleSystem.MinMaxCurve zeroCurve = new ParticleSystem.MinMaxCurve(0f);
                    switch (rotAxes)
                    {
                        case "xyz":
                            rot.x = angCurve;
                            rot.y = angCurve;
                            rot.z = angCurve;
                            break;
                        case "x":
                            rot.x = angCurve;
                            rot.y = zeroCurve;
                            rot.z = zeroCurve;
                            break;
                        case "z":
                            rot.x = zeroCurve;
                            rot.y = zeroCurve;
                            rot.z = angCurve;
                            break;
                        case "none":
                            rot.enabled = false;
                            break;
                        case "y":
                        default:
                            rot.x = zeroCurve;
                            rot.y = angCurve;
                            rot.z = zeroCurve;
                            break;
                    }
                }
                else
                {
                    rot.separateAxes = false;
                    rot.z = ToMinMaxCurveRadians(layer.Motion.AngularVelocity);
                }
            }

            // Drag (Limit Velocity Over Lifetime — deterministic linear brake drag)
            if (!isStaticMeshAnimated && layer.Motion != null && layer.Motion.Drag.HasValue && layer.Motion.Drag.Value > 0f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.separateAxes = false;
                lim.limit = 0f;
                lim.dampen = 0f;
                lim.drag = new ParticleSystem.MinMaxCurve(layer.Motion.Drag.Value);
                lim.multiplyDragByParticleSize = false;
                lim.multiplyDragByParticleVelocity = false;
            }

            // Noise module
            if (!isStaticMeshAnimated && layer.Motion != null && layer.Motion.NoiseStrength.HasValue && layer.Motion.NoiseStrength.Value > 0f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = new ParticleSystem.MinMaxCurve(layer.Motion.NoiseStrength.Value);
                noise.frequency = layer.Motion.NoiseFrequency ?? 1.0f;
            }

            // Curves: Scale, Alpha, Speed, Custom1
            if (layer.Curves.TryGetValue("scaleOverLifetime", out var scaleKeys) && scaleKeys.Count >= 2)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = BuildAnimationCurveMinMax(scaleKeys);
            }

            if (layer.Curves.TryGetValue("alphaOverLifetime", out var alphaKeys) && alphaKeys.Count >= 2)
            {
                var col = ps.colorOverLifetime;
                col.enabled = true;
                col.color = BuildAlphaGradient(alphaKeys);
            }

            if (layer.Curves.TryGetValue("speedOverLifetime", out var speedKeys) && speedKeys.Count >= 2)
            {
                var vol = ps.velocityOverLifetime;
                vol.enabled = true;
                vol.speedModifier = BuildAnimationCurveMinMax(speedKeys);
            }

            bool hasCustom1 = LayerHasCustom1Curves(layer) ||
                              (resolvedMat != null && resolvedMat.IsKeywordEnabled("_USE_CUSTOM_STREAMS"));

            if (hasCustom1)
            {
                var cd = ps.customData;
                cd.enabled = true;
                cd.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
                cd.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 4);

                List<float[]> xKeys = GetCustomCurve(layer, "custom1X", "dissolveOverLifetime");
                List<float[]> yKeys = GetCustomCurve(layer, "custom1Y", null);
                List<float[]> zKeys = GetCustomCurve(layer, "custom1Z", "emissionOverLifetime");
                List<float[]> wKeys = GetCustomCurve(layer, "custom1W", null);

                bool isHeatHaze = contractInfo != null &&
                                  string.Equals(contractInfo.ContractId, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase);

                cd.SetVector(ParticleSystemCustomData.Custom1, 0, xKeys != null ? BuildAnimationCurveMinMax(xKeys) : new ParticleSystem.MinMaxCurve(isHeatHaze ? 1f : 0f));
                cd.SetVector(ParticleSystemCustomData.Custom1, 1, yKeys != null ? BuildAnimationCurveMinMax(yKeys) : new ParticleSystem.MinMaxCurve(1f));
                cd.SetVector(ParticleSystemCustomData.Custom1, 2, zKeys != null ? BuildAnimationCurveMinMax(zKeys) : new ParticleSystem.MinMaxCurve(0f));
                cd.SetVector(ParticleSystemCustomData.Custom1, 3, wKeys != null ? BuildAnimationCurveMinMax(wKeys) : new ParticleSystem.MinMaxCurve(0f));
            }

            // Renderer configuration + Unity 6 iron rules!
            psr.sharedMaterial = resolvedMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            // Unity 6 iron rule #1: disable GPU Instancing on Shuriken mesh/custom-stream particles
            psr.enableGPUInstancing = false;

            string effectiveAlignStr = layerOverride != null && !string.IsNullOrWhiteSpace(layerOverride.RenderAlignment)
                ? layerOverride.RenderAlignment
                : (layer.Motion != null ? layer.Motion.Alignment : null);

            psr.renderMode = resolvedRenderMode;
            if (resolvedRenderMode == ParticleSystemRenderMode.Mesh && resolvedMesh != null)
            {
                psr.mesh = resolvedMesh;
                // Unity 6 iron rule #2: default Local alignment for 3D meshes
                psr.alignment = ParseAlignment(effectiveAlignStr, ParticleSystemRenderSpace.Local);
            }
            else if (resolvedRenderMode == ParticleSystemRenderMode.Stretch)
            {
                psr.lengthScale = layerOverride != null && layerOverride.StretchedLengthScale.HasValue
                    ? layerOverride.StretchedLengthScale.Value
                    : 2.0f;
                psr.velocityScale = layerOverride != null && layerOverride.StretchedVelocityScale.HasValue
                    ? layerOverride.StretchedVelocityScale.Value
                    : 0.1f;
                psr.alignment = ParseAlignment(effectiveAlignStr, ParticleSystemRenderSpace.Velocity);
            }
            else if (resolvedRenderMode == ParticleSystemRenderMode.HorizontalBillboard)
            {
                psr.alignment = ParseAlignment(effectiveAlignStr, ParticleSystemRenderSpace.World);
            }
            else
            {
                psr.alignment = ParseAlignment(effectiveAlignStr, ParticleSystemRenderSpace.View);
                if (role == "mesh_emitter" && resolvedMesh == null)
                {
                    result.Warnings.Add($"Layer '{layer.Id}' has role='mesh_emitter' without a resolved Mesh; fell back to Billboard.");
                }
            }

            if (layerOverride != null && layerOverride.SortingFudge.HasValue)
            {
                psr.sortingFudge = layerOverride.SortingFudge.Value;
            }
            if (layerOverride != null && layerOverride.Pivot != null && layerOverride.Pivot.Length == 3)
            {
                psr.pivot = new Vector3(layerOverride.Pivot[0], layerOverride.Pivot[1], layerOverride.Pivot[2]);
            }

            // Unity 6 iron rule #3: align Custom1XYZW to TEXCOORD1.xyzw by explicitly including UV2 before Custom1XYZW
            if (hasCustom1)
            {
                bool includeNormal = useMeshMode || (contractInfo != null && contractInfo.RequiresNormals);
                var streams = new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position
                };
                if (includeNormal)
                {
                    streams.Add(ParticleSystemVertexStream.Normal);
                }
                streams.Add(ParticleSystemVertexStream.Color);
                streams.Add(ParticleSystemVertexStream.UV);
                streams.Add(ParticleSystemVertexStream.UV2);
                streams.Add(ParticleSystemVertexStream.Custom1XYZW);
                psr.SetActiveVertexStreams(streams);
            }
        }

        private static HashSet<string> CollectMaterialsNeedingCustomStreams(OpenVfxSpec spec)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < spec.Layers.Count; i++)
            {
                OpenVfxLayerSpec layer = spec.Layers[i];
                if (!string.IsNullOrEmpty(layer.MaterialId) && LayerHasCustom1Curves(layer))
                {
                    set.Add(layer.MaterialId);
                }
            }
            return set;
        }

        private static bool LayerHasCustom1Curves(OpenVfxLayerSpec layer)
        {
            if (layer == null || layer.Curves == null) return false;
            return layer.Curves.ContainsKey("dissolveOverLifetime") ||
                   layer.Curves.ContainsKey("emissionOverLifetime") ||
                   layer.Curves.ContainsKey("custom1X") ||
                   layer.Curves.ContainsKey("custom1Y") ||
                   layer.Curves.ContainsKey("custom1Z") ||
                   layer.Curves.ContainsKey("custom1W");
        }

        private static List<float[]> GetCustomCurve(OpenVfxLayerSpec layer, string primaryKey, string fallbackKey)
        {
            if (layer.Curves.TryGetValue(primaryKey, out var primary) && primary != null && primary.Count >= 2)
            {
                return primary;
            }
            if (!string.IsNullOrEmpty(fallbackKey) && layer.Curves.TryGetValue(fallbackKey, out var fb) && fb != null && fb.Count >= 2)
            {
                return fb;
            }
            return null;
        }

        private static void ApplyBlendAndCull(Material mat, OpenVfxMaterialSpec matSpec, OpenVfxShaderContractInfo info)
        {
            string blend = (matSpec.BlendMode ?? info.DefaultBlendMode ?? "alpha").ToLowerInvariant();
            string cull = (matSpec.CullMode ?? info.DefaultCullMode ?? "off").ToLowerInvariant();

            BlendMode src = BlendMode.SrcAlpha;
            BlendMode dst = BlendMode.OneMinusSrcAlpha;
            float zWrite = 0f;
            int queue = 3000;

            switch (blend)
            {
                case "additive":
                    src = BlendMode.SrcAlpha;
                    dst = BlendMode.One;
                    queue = 3001;
                    break;
                case "soft_additive":
                    src = BlendMode.OneMinusDstColor;
                    dst = BlendMode.One;
                    queue = 3001;
                    break;
                case "premultiplied":
                    src = BlendMode.One;
                    dst = BlendMode.OneMinusSrcAlpha;
                    break;
                case "multiply":
                    src = BlendMode.DstColor;
                    dst = BlendMode.Zero;
                    break;
                case "opaque":
                    src = BlendMode.One;
                    dst = BlendMode.Zero;
                    zWrite = 1f;
                    queue = 2000;
                    break;
                case "alpha_clip":
                    if (mat.HasProperty("_AlphaClip"))
                    {
                        src = BlendMode.One;
                        dst = BlendMode.Zero;
                        zWrite = 1f;
                        queue = 2450;
                        mat.SetFloat("_AlphaClip", 1f);
                        mat.EnableKeyword("_ALPHACLIP_ON");
                        mat.EnableKeyword("_ALPHATEST_ON");
                    }
                    else
                    {
                        // Shader has no alpha-clip pass; use depth-writing alpha blend so dissolve alpha still fades cleanly
                        src = BlendMode.SrcAlpha;
                        dst = BlendMode.OneMinusSrcAlpha;
                        zWrite = 1f;
                        queue = 3004;
                    }
                    break;
                default:
                    src = BlendMode.SrcAlpha;
                    dst = BlendMode.OneMinusSrcAlpha;
                    if (string.Equals(info.ContractId, OpenVfxSchemaConstants.ContractCelMeshExplosion, StringComparison.OrdinalIgnoreCase) &&
                        cull == "back")
                    {
                        zWrite = 1f;
                        queue = 3006;
                    }
                    break;
            }

            if (string.Equals(info.ContractId, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase))
            {
                queue = 3050;
            }
            else if (string.Equals(info.ContractId, OpenVfxSchemaConstants.ContractGroundDecal, StringComparison.OrdinalIgnoreCase))
            {
                queue = 2950;
            }

            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)src);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)dst);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", zWrite);

            CullMode cullEnum = CullMode.Off;
            if (cull == "front") cullEnum = CullMode.Front;
            else if (cull == "back") cullEnum = CullMode.Back;

            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)cullEnum);
            mat.renderQueue = queue;
        }

        private static void ApplyJsonParamToMaterial(Material mat, string propName, JsonValue val, string keywordWhenTrue)
        {
            if (val == null || val.Kind == JsonValueKind.Null) return;
            Shader shader = mat.shader;
            if (shader == null) return;

            int propIdx = shader.FindPropertyIndex(propName);
            if (propIdx < 0) return;

            ShaderPropertyType propType = shader.GetPropertyType(propIdx);
            switch (propType)
            {
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    float f = val.Kind == JsonValueKind.Bool ? (val.BoolValue ? 1f : 0f) : val.AsFloat(0f);
                    mat.SetFloat(propName, f);
                    if (!string.IsNullOrEmpty(keywordWhenTrue))
                    {
                        if (f > 0.5f) mat.EnableKeyword(keywordWhenTrue);
                        else mat.DisableKeyword(keywordWhenTrue);
                    }
                    break;

                case ShaderPropertyType.Int:
                    int iv = val.Kind == JsonValueKind.Bool ? (val.BoolValue ? 1 : 0) : val.AsInt(0);
                    mat.SetInteger(propName, iv);
                    break;

                case ShaderPropertyType.Color:
                    float[] cArr = OpenVfxJsonHelpers.JsonToFloatArray(val, 4);
                    if (cArr != null)
                    {
                        mat.SetColor(propName, new Color(cArr[0], cArr[1], cArr[2], cArr[3]));
                    }
                    else
                    {
                        float[] c3 = OpenVfxJsonHelpers.JsonToFloatArray(val, 3);
                        if (c3 != null) mat.SetColor(propName, new Color(c3[0], c3[1], c3[2], 1f));
                    }
                    break;

                case ShaderPropertyType.Vector:
                    if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 2)
                    {
                        float x = val[0].AsFloat(0f);
                        float y = val[1].AsFloat(0f);
                        float z = val.ArrayItems.Count >= 3 ? val[2].AsFloat(0f) : 0f;
                        float w = val.ArrayItems.Count >= 4 ? val[3].AsFloat(0f) : 0f;
                        mat.SetVector(propName, new Vector4(x, y, z, w));
                    }
                    break;
            }
        }

        private static void ApplyFirstMatchingColor(Material mat, string[] candidates, Color color)
        {
            string prop = FindFirstProperty(mat, candidates);
            if (!string.IsNullOrEmpty(prop))
            {
                mat.SetColor(prop, color);
            }
        }

        private static void ApplyFirstMatchingFloat(Material mat, string[] candidates, float value)
        {
            string prop = FindFirstProperty(mat, candidates);
            if (!string.IsNullOrEmpty(prop))
            {
                mat.SetFloat(prop, value);
            }
        }

        private static string FindFirstProperty(Material mat, string[] candidates)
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

        private static void ApplyTransform(Transform tr, OpenVfxTransformSpec spec)
        {
            if (spec == null) return;
            if (spec.Position != null && spec.Position.Length == 3)
            {
                tr.localPosition = new Vector3(spec.Position[0], spec.Position[1], spec.Position[2]);
            }
            if (spec.RotationEuler != null && spec.RotationEuler.Length == 3)
            {
                tr.localEulerAngles = new Vector3(spec.RotationEuler[0], spec.RotationEuler[1], spec.RotationEuler[2]);
            }
            if (spec.Scale != null && spec.Scale.Length == 3)
            {
                tr.localScale = new Vector3(spec.Scale[0], spec.Scale[1], spec.Scale[2]);
            }
        }

        private static ParticleSystem.MinMaxCurve ToMinMaxCurve(OpenVfxRange range, float fallback)
        {
            if (range == null) return new ParticleSystem.MinMaxCurve(fallback);
            if (range.IsRange || Math.Abs(range.Max - range.Min) > 1e-6f)
            {
                return new ParticleSystem.MinMaxCurve(range.Min, range.Max);
            }
            return new ParticleSystem.MinMaxCurve(range.Min);
        }

        private static ParticleSystem.MinMaxCurve ToMinMaxCurveRadians(OpenVfxRange degRange)
        {
            if (degRange == null) return new ParticleSystem.MinMaxCurve(0f);
            float minRad = degRange.Min * Mathf.Deg2Rad;
            float maxRad = degRange.Max * Mathf.Deg2Rad;
            if (degRange.IsRange || Math.Abs(maxRad - minRad) > 1e-6f)
            {
                return new ParticleSystem.MinMaxCurve(minRad, maxRad);
            }
            return new ParticleSystem.MinMaxCurve(minRad);
        }

        private static ParticleSystem.MinMaxCurve BuildAnimationCurveMinMax(List<float[]> keys)
        {
            float maxAbs = 1f;
            for (int i = 0; i < keys.Count; i++)
            {
                float a = Math.Abs(keys[i][1]);
                if (a > maxAbs) maxAbs = a;
            }

            var anim = new AnimationCurve();
            for (int i = 0; i < keys.Count; i++)
            {
                float t = Mathf.Clamp01(keys[i][0]);
                float normalizedVal = keys[i][1] / maxAbs;
                anim.AddKey(new Keyframe(t, normalizedVal));
            }
            return new ParticleSystem.MinMaxCurve(maxAbs, anim);
        }

        private static ParticleSystem.MinMaxGradient BuildAlphaGradient(List<float[]> alphaKeys)
        {
            var grad = new Gradient();
            int count = Math.Min(8, alphaKeys.Count);
            var unityAlphaKeys = new GradientAlphaKey[count];
            for (int i = 0; i < count; i++)
            {
                int srcIdx = count == alphaKeys.Count ? i : (int)Math.Round((double)i * (alphaKeys.Count - 1) / (count - 1));
                unityAlphaKeys[i] = new GradientAlphaKey(Mathf.Clamp01(alphaKeys[srcIdx][1]), Mathf.Clamp01(alphaKeys[srcIdx][0]));
            }

            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                unityAlphaKeys);
            return new ParticleSystem.MinMaxGradient(grad);
        }

        private static ParticleSystemShapeType ParseShapeType(string shape)
        {
            switch ((shape ?? string.Empty).ToLowerInvariant())
            {
                case "hemisphere": return ParticleSystemShapeType.Hemisphere;
                case "cone": return ParticleSystemShapeType.Cone;
                case "box": return ParticleSystemShapeType.Box;
                case "circle": return ParticleSystemShapeType.Circle;
                case "edge": return ParticleSystemShapeType.SingleSidedEdge;
                case "mesh": return ParticleSystemShapeType.Mesh;
                default: return ParticleSystemShapeType.Sphere;
            }
        }

        private static ParticleSystemRenderSpace ParseAlignment(string alignment, ParticleSystemRenderSpace fallback)
        {
            switch ((alignment ?? string.Empty).ToLowerInvariant())
            {
                case "view": return ParticleSystemRenderSpace.View;
                case "world": return ParticleSystemRenderSpace.World;
                case "local": return ParticleSystemRenderSpace.Local;
                case "velocity": return ParticleSystemRenderSpace.Velocity;
                case "facing": return ParticleSystemRenderSpace.Facing;
                default: return fallback;
            }
        }

        private static TextureWrapMode ParseWrapMode(string wrap, TextureWrapMode fallback)
        {
            switch ((wrap ?? string.Empty).ToLowerInvariant())
            {
                case "clamp": return TextureWrapMode.Clamp;
                case "mirror": return TextureWrapMode.Mirror;
                case "repeat": return TextureWrapMode.Repeat;
                default: return fallback;
            }
        }

        private static FilterMode ParseFilterMode(string filter)
        {
            switch ((filter ?? string.Empty).ToLowerInvariant())
            {
                case "point": return FilterMode.Point;
                case "trilinear": return FilterMode.Trilinear;
                default: return FilterMode.Bilinear;
            }
        }

        private static string ResolveBundleDirectory(string bundlePath)
        {
            string full = Path.GetFullPath(bundlePath.Trim());
            if (File.Exists(full) && string.Equals(Path.GetFileName(full), OpenVfxSchemaConstants.SpecFileName, StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(full);
            }
            if (!Directory.Exists(full))
            {
                throw new DirectoryNotFoundException($"OpenVFX bundle directory does not exist: '{full}'.");
            }
            return full;
        }

        private static string ResolveSafeBundleRelativePath(string bundleDir, string relPath)
        {
            string cleaned = relPath.Replace('\\', '/').Trim();
            if (Path.IsPathRooted(cleaned) || cleaned.Contains(".."))
            {
                throw new InvalidOperationException($"Unsafe bundle relative path rejected: '{relPath}'.");
            }

            string fullBundle = Path.GetFullPath(bundleDir);
            string combined = Path.GetFullPath(Path.Combine(fullBundle, cleaned));
            if (!combined.StartsWith(fullBundle, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Bundle path traversal rejected: '{relPath}'.");
            }
            return combined;
        }

        private static string NormalizeOutputAssetDir(string outputAssetDir, string effectId)
        {
            string normalized = outputAssetDir.Trim().Replace('\\', '/').TrimEnd('/');
            if (!normalized.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Output asset directory must be inside 'Assets/' (got '{outputAssetDir}').",
                    nameof(outputAssetDir));
            }

            if (normalized.Equals("Assets", StringComparison.OrdinalIgnoreCase))
            {
                return "Assets/OpenVFXCompiled/" + OpenVfxSchemaConstants.SanitizeIdentifier(effectId, "fx_compiled");
            }

            return normalized;
        }

        private static string TryToUnityAssetPath(string diskPath)
        {
            string fullDisk = Path.GetFullPath(diskPath).Replace('\\', '/');
            string dataPath = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            if (fullDisk.StartsWith(dataPath + "/", StringComparison.OrdinalIgnoreCase))
            {
                return "Assets/" + fullDisk.Substring(dataPath.Length + 1);
            }
            return null;
        }

        private static void EnsureAssetFolder(string assetDir)
        {
            string normalized = assetDir.Replace('\\', '/').TrimEnd('/');
            string[] parts = normalized.Split('/');
            if (parts.Length == 0) return;

            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
