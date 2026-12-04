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
                for (int i = 0; i < effectiveSpec.Layers.Count; i++)
                {
                    OpenVfxLayerSpec layer = effectiveSpec.Layers[i];
                    BuildLayerObject(
                        root.transform,
                        layer,
                        effectiveSpec,
                        meshesById,
                        materialsById,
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
                mat.shader = shader;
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
            OpenVfxShaderContractInfo contractInfo = !string.IsNullOrEmpty(layer.MaterialId) && materialContractsById.TryGetValue(layer.MaterialId, out var ci) ? ci : null;

            string role = (layer.Role ?? "mesh_emitter").ToLowerInvariant();
            switch (role)
            {
                case "point_light":
                    ConfigurePointLight(go, layer.Light);
                    break;

                case "static_mesh":
                    ConfigureStaticMesh(go, resolvedMesh, resolvedMat, isDecal: false, decalSpec: null, meshAssetDir, ref cachedUnitCube);
                    break;

                case "decal_projector":
                    ConfigureStaticMesh(go, resolvedMesh, resolvedMat, isDecal: true, decalSpec: layer.Decal, meshAssetDir, ref cachedUnitCube);
                    break;

                case "mesh_emitter":
                case "billboard_emitter":
                case "ribbon_trail":
                case "distortion_shell":
                case "gpu_swarm":
                case "sprite_2d":
                default:
                    ConfigureParticleLayer(go, layer, spec, resolvedMesh, resolvedMat, contractInfo, role, seed, result);
                    break;
            }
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
            Mesh mesh,
            Material mat,
            bool isDecal,
            OpenVfxDecalSpec decalSpec,
            string meshAssetDir,
            ref Mesh cachedUnitCube)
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

            if (isDecal && decalSpec != null && decalSpec.Size != null && decalSpec.Size.Length == 3)
            {
                Vector3 currentScale = go.transform.localScale;
                bool isUnitScale = Math.Abs(currentScale.x - 1f) < 1e-4f &&
                                   Math.Abs(currentScale.y - 1f) < 1e-4f &&
                                   Math.Abs(currentScale.z - 1f) < 1e-4f;
                if (isUnitScale)
                {
                    go.transform.localScale = new Vector3(decalSpec.Size[0], decalSpec.Size[1], decalSpec.Size[2]);
                }
            }

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void ConfigureParticleLayer(
            GameObject go,
            OpenVfxLayerSpec layer,
            OpenVfxSpec spec,
            Mesh resolvedMesh,
            Material resolvedMat,
            OpenVfxShaderContractInfo contractInfo,
            string role,
            uint seed,
            OpenVfxCompileResult result)
        {
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();

            ps.useAutoRandomSeed = false;
            ps.randomSeed = seed;

            // Main module
            var main = ps.main;
            float specDuration = spec.Timing != null && spec.Timing.Duration > 0.05f ? spec.Timing.Duration : 2.0f;
            main.duration = layer.Timing != null && layer.Timing.Duration.HasValue && layer.Timing.Duration.Value > 0.01f
                ? layer.Timing.Duration.Value
                : specDuration;
            main.loop = spec.Timing != null && spec.Timing.Loop;
            main.prewarm = main.loop && spec.Timing != null && spec.Timing.Warmup > 0f;
            main.playOnAwake = true;
            main.startDelay = new ParticleSystem.MinMaxCurve(layer.Timing != null ? Math.Max(0f, layer.Timing.Delay) : 0f);
            main.startLifetime = ToMinMaxCurve(layer.Timing != null ? layer.Timing.Lifetime : null, 1.0f);
            main.startSpeed = ToMinMaxCurve(layer.Motion != null ? layer.Motion.Speed : null, 0f);
            main.startSize = ToMinMaxCurve(layer.Motion != null ? layer.Motion.StartSize : null, 1.0f);

            if (layer.Motion != null && layer.Motion.StartRotation != null)
            {
                main.startRotation = ToMinMaxCurveRadians(layer.Motion.StartRotation);
            }

            main.gravityModifier = new ParticleSystem.MinMaxCurve(layer.Motion != null && layer.Motion.Gravity.HasValue ? layer.Motion.Gravity.Value : 0f);
            main.maxParticles = layer.Emission != null && layer.Emission.MaxParticles.HasValue
                ? Math.Max(1, layer.Emission.MaxParticles.Value)
                : 128;

            bool useWorldSim = layer.Motion != null &&
                               string.Equals(layer.Motion.SimulationSpace, "world", StringComparison.OrdinalIgnoreCase);
            main.simulationSpace = useWorldSim ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;

            // Emission module
            var emission = ps.emission;
            emission.enabled = true;
            if (layer.Emission != null)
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

            // Shape module
            var shape = ps.shape;
            if (layer.Motion != null && !string.IsNullOrEmpty(layer.Motion.Shape) &&
                !string.Equals(layer.Motion.Shape, "point", StringComparison.OrdinalIgnoreCase))
            {
                shape.enabled = true;
                shape.shapeType = ParseShapeType(layer.Motion.Shape);
                if (layer.Motion.ShapeRadius.HasValue) shape.radius = Math.Max(0.001f, layer.Motion.ShapeRadius.Value);
                if (layer.Motion.ShapeAngle.HasValue) shape.angle = Mathf.Clamp(layer.Motion.ShapeAngle.Value, 0f, 180f);
            }
            else
            {
                shape.enabled = false;
            }

            // Rotation Over Lifetime
            if (layer.Motion != null && layer.Motion.AngularVelocity != null)
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = ToMinMaxCurveRadians(layer.Motion.AngularVelocity);
            }

            // Drag (Limit Velocity Over Lifetime)
            if (layer.Motion != null && layer.Motion.Drag.HasValue && layer.Motion.Drag.Value > 0f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.drag = new ParticleSystem.MinMaxCurve(layer.Motion.Drag.Value);
            }

            // Noise module
            if (layer.Motion != null && layer.Motion.NoiseStrength.HasValue && layer.Motion.NoiseStrength.Value > 0f)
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

            bool useMeshMode = (role == "mesh_emitter" || resolvedMesh != null) && resolvedMesh != null;
            if (useMeshMode)
            {
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                psr.mesh = resolvedMesh;
                // Unity 6 iron rule #2: default Local alignment for 3D meshes
                psr.alignment = ParseAlignment(layer.Motion != null ? layer.Motion.Alignment : null, ParticleSystemRenderSpace.Local);
            }
            else
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                psr.alignment = ParseAlignment(layer.Motion != null ? layer.Motion.Alignment : null, ParticleSystemRenderSpace.View);
                if (role == "mesh_emitter" && resolvedMesh == null)
                {
                    result.Warnings.Add($"Layer '{layer.Id}' has role='mesh_emitter' without a resolved Mesh; fell back to Billboard.");
                }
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
                    src = BlendMode.One;
                    dst = BlendMode.Zero;
                    zWrite = 1f;
                    queue = 2450;
                    mat.EnableKeyword("_ALPHATEST_ON");
                    break;
                default:
                    src = BlendMode.SrcAlpha;
                    dst = BlendMode.OneMinusSrcAlpha;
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
