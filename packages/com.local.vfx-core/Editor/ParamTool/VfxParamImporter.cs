using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if HAS_VFX_GRAPH
using UnityEngine.VFX;
#endif

namespace Local.VfxCore.Editor.ParamTool
{
    public sealed class VfxImportOptions
    {
        /// <summary>Optional override for source prefab asset path (defaults to meta.sourcePrefabPath in JSON).</summary>
        public string SourcePrefabPathOverride { get; set; }

        /// <summary>Optional target _mod.prefab path. Must NEVER equal source prefab path.</summary>
        public string TargetPrefabPath { get; set; }

        /// <summary>Optional directory for generated _mod.mat files. Defaults to each material's original directory.</summary>
        public string TargetMaterialDirectory { get; set; }
    }

    public sealed class VfxImportResult
    {
        public string SourcePrefabPath { get; set; }
        public string OutputPrefabPath { get; set; }
        public Dictionary<string, string> MaterialKeyToOutputPath { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// Applies a deterministic VFX recipe JSON to produce a non-destructive *_mod.prefab
    /// and *_mod.mat copies. Never overwrites source Prefabs or source Materials.
    /// </summary>
    public static class VfxParamImporter
    {
        public static VfxImportResult ImportFromFile(string jsonFilePath, VfxImportOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(jsonFilePath) || !File.Exists(jsonFilePath))
            {
                throw new FileNotFoundException($"Recipe JSON file not found: '{jsonFilePath}'.", jsonFilePath);
            }

            string jsonText = File.ReadAllText(jsonFilePath);
            JsonValue doc = DeterministicJson.Parse(jsonText);
            return ImportFromJson(doc, options);
        }

        public static VfxImportResult ImportFromJson(JsonValue doc, VfxImportOptions options = null)
        {
            if (doc == null || doc.Kind != JsonValueKind.Object)
            {
                throw new ArgumentException("Recipe JSON root must be an object.", nameof(doc));
            }

            options ??= new VfxImportOptions();

            JsonValue meta = doc["meta"];
            string sourcePrefabPath = !string.IsNullOrWhiteSpace(options.SourcePrefabPathOverride)
                ? VfxRecipeSchema.NormalizeAssetPath(options.SourcePrefabPathOverride)
                : ResolveSourcePrefabPath(meta);

            if (string.IsNullOrWhiteSpace(sourcePrefabPath))
            {
                throw new InvalidOperationException("Cannot determine source Prefab path from JSON meta or override.");
            }

            string targetPrefabPath = !string.IsNullOrWhiteSpace(options.TargetPrefabPath)
                ? VfxRecipeSchema.NormalizeAssetPath(options.TargetPrefabPath)
                : VfxRecipeSchema.BuildModAssetPath(sourcePrefabPath);

            // Hard safety rule: never overwrite source Prefab
            VfxRecipeSchema.AssertNotOverwritingSource(sourcePrefabPath, targetPrefabPath, "Prefab");

            string targetPrefabDir = VfxRecipeSchema.NormalizeAssetPath(Path.GetDirectoryName(targetPrefabPath));
            if (!string.IsNullOrEmpty(targetPrefabDir))
            {
                VfxRecipeSchema.EnsureAssetFolderExists(targetPrefabDir);
            }

            var result = new VfxImportResult
            {
                SourcePrefabPath = sourcePrefabPath,
                OutputPrefabPath = targetPrefabPath
            };

            // Step 1: Materialize all _mod.mat copies first
            var modMaterials = new Dictionary<string, Material>(StringComparer.Ordinal);
            JsonValue materialsJson = doc["materials"];
            if (materialsJson != null && materialsJson.Kind == JsonValueKind.Object)
            {
                var usedMatPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in materialsJson.ObjectItems)
                {
                    string matKey = kv.Key;
                    Material modMat = CreateOrUpdateModMaterial(
                        matKey,
                        kv.Value,
                        options.TargetMaterialDirectory,
                        usedMatPaths,
                        result);

                    if (modMat != null)
                    {
                        modMaterials[matKey] = modMat;
                    }
                }
            }

            AssetDatabase.SaveAssets();

            // Step 2: Load isolated copy of source Prefab, apply node/component changes, save as *_mod.prefab
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(sourcePrefabPath);
            if (prefabRoot == null)
            {
                throw new FileNotFoundException($"Failed to load source Prefab at '{sourcePrefabPath}'.", sourcePrefabPath);
            }

            try
            {
                var hierarchyMap = HierarchyPathMap.Build(prefabRoot);
                JsonValue nodesArr = doc["nodes"];
                if (nodesArr != null && nodesArr.Kind == JsonValueKind.Array)
                {
                    for (int i = 0; i < nodesArr.ArrayItems.Count; i++)
                    {
                        ApplyNode(nodesArr[i], hierarchyMap, modMaterials, result.Warnings);
                    }
                }

                bool saved = false;
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, targetPrefabPath, out saved);
                if (!saved)
                {
                    throw new IOException($"PrefabUtility.SaveAsPrefabAsset failed for '{targetPrefabPath}'.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return result;
        }

        private static string ResolveSourcePrefabPath(JsonValue meta)
        {
            if (meta == null || meta.Kind != JsonValueKind.Object) return string.Empty;

            string guid = meta["sourcePrefabGuid"]?.AsString(string.Empty);
            if (!string.IsNullOrEmpty(guid))
            {
                string byGuid = VfxRecipeSchema.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guid));
                if (!string.IsNullOrEmpty(byGuid)) return byGuid;
            }

            return VfxRecipeSchema.NormalizeAssetPath(meta["sourcePrefabPath"]?.AsString(string.Empty));
        }

        private static Material CreateOrUpdateModMaterial(
            string matKey,
            JsonValue matJson,
            string overrideMaterialDir,
            HashSet<string> usedMatPaths,
            VfxImportResult result)
        {
            if (matJson == null || matJson.Kind != JsonValueKind.Object) return null;

            string origGuid = matJson["originalGuid"]?.AsString(string.Empty);
            string origPath = !string.IsNullOrEmpty(origGuid)
                ? VfxRecipeSchema.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(origGuid))
                : string.Empty;
            if (string.IsNullOrEmpty(origPath))
            {
                origPath = VfxRecipeSchema.NormalizeAssetPath(matJson["originalAssetPath"]?.AsString(string.Empty));
            }

            Material sourceMat = !string.IsNullOrEmpty(origPath)
                ? AssetDatabase.LoadAssetAtPath<Material>(origPath)
                : null;

            string fallbackSourcePath = !string.IsNullOrEmpty(origPath)
                ? origPath
                : $"Assets/{SanitizeFileName(matJson["name"]?.AsString("VfxMaterial"))}.mat";

            string targetMatPath = VfxRecipeSchema.BuildModAssetPath(fallbackSourcePath, overrideMaterialDir);
            int dedup = 2;
            while (usedMatPaths.Contains(targetMatPath) || VfxRecipeSchema.ArePathsEqual(targetMatPath, origPath))
            {
                string dir = VfxRecipeSchema.NormalizeAssetPath(Path.GetDirectoryName(targetMatPath));
                string stem = Path.GetFileNameWithoutExtension(targetMatPath);
                targetMatPath = string.IsNullOrEmpty(dir)
                    ? $"{stem}_{dedup++}.mat"
                    : $"{dir}/{stem}_{dedup++}.mat";
            }

            // Hard safety rule: never overwrite source Material
            VfxRecipeSchema.AssertNotOverwritingSource(origPath, targetMatPath, "Material");
            usedMatPaths.Add(targetMatPath);

            string targetMatDir = VfxRecipeSchema.NormalizeAssetPath(Path.GetDirectoryName(targetMatPath));
            if (!string.IsNullOrEmpty(targetMatDir))
            {
                VfxRecipeSchema.EnsureAssetFolderExists(targetMatDir);
            }

            string shaderName = matJson["shaderName"]?.AsString(string.Empty);
            Shader targetShader = !string.IsNullOrEmpty(shaderName) ? Shader.Find(shaderName) : null;

            Material workingMat;
            if (sourceMat != null)
            {
                workingMat = new Material(sourceMat);
                if (targetShader != null && workingMat.shader != targetShader)
                {
                    workingMat.shader = targetShader;
                }
            }
            else
            {
                if (targetShader == null)
                {
                    result.Warnings.Add($"Material '{matKey}' shader '{shaderName}' not found; falling back to Hidden/InternalErrorShader.");
                    targetShader = Shader.Find("Hidden/InternalErrorShader") ?? Shader.Find("Universal Render Pipeline/Unlit");
                }
                workingMat = new Material(targetShader);
            }

            ApplyMaterialProperties(workingMat, matJson, result.Warnings);

            Material existingMod = AssetDatabase.LoadAssetAtPath<Material>(targetMatPath);
            Material finalAsset;
            if (existingMod != null)
            {
                EditorUtility.CopySerialized(workingMat, existingMod);
                existingMod.name = Path.GetFileNameWithoutExtension(targetMatPath);
                EditorUtility.SetDirty(existingMod);
                UnityEngine.Object.DestroyImmediate(workingMat);
                finalAsset = existingMod;
            }
            else
            {
                workingMat.name = Path.GetFileNameWithoutExtension(targetMatPath);
                AssetDatabase.CreateAsset(workingMat, targetMatPath);
                finalAsset = workingMat;
            }

            result.MaterialKeyToOutputPath[matKey] = targetMatPath;
            return finalAsset;
        }

        private static void ApplyMaterialProperties(Material mat, JsonValue matJson, List<string> warnings)
        {
            if (matJson.TryGetProperty("renderQueue", out JsonValue rq))
            {
                mat.renderQueue = rq.AsInt(mat.renderQueue);
            }

            if (matJson.TryGetProperty("enableInstancing", out JsonValue inst))
            {
                mat.enableInstancing = inst.AsBool(mat.enableInstancing);
            }

            if (matJson.TryGetProperty("doubleSidedGI", out JsonValue dsgi))
            {
                mat.doubleSidedGI = dsgi.AsBool(mat.doubleSidedGI);
            }

            if (matJson.TryGetProperty("globalIlluminationFlags", out JsonValue giVal))
            {
                string giStr = giVal.AsString();
                if (!string.IsNullOrEmpty(giStr) && Enum.TryParse(giStr, true, out MaterialGlobalIlluminationFlags giFlags))
                {
                    mat.globalIlluminationFlags = giFlags;
                }
            }

            // Replace local shader keywords cleanly
            if (matJson.TryGetProperty("keywords", out JsonValue kwArr) && kwArr.Kind == JsonValueKind.Array)
            {
                var desiredKeywords = new string[kwArr.ArrayItems.Count];
                for (int i = 0; i < kwArr.ArrayItems.Count; i++)
                {
                    desiredKeywords[i] = kwArr[i].AsString(string.Empty);
                }

                mat.shaderKeywords = desiredKeywords;
            }

            if (matJson.TryGetProperty("properties", out JsonValue propsObj) && propsObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in propsObj.ObjectItems)
                {
                    string propName = kv.Key;
                    JsonValue pObj = kv.Value;
                    if (pObj == null || pObj.Kind != JsonValueKind.Object) continue;
                    if (!mat.HasProperty(propName)) continue;

                    string pType = pObj["type"]?.AsString(string.Empty) ?? string.Empty;
                    switch (pType)
                    {
                        case "Color":
                        {
                            Color current = mat.GetColor(propName);
                            Color target = VfxRecipeSchema.DecodeColor(pObj["value"], current);
                            // Skip redundant SetColor when unchanged to avoid Unity Linear<->sRGB 1-ULP drift on non-HDR colors.
                            if (Mathf.Abs(current.r - target.r) > 1e-7f ||
                                Mathf.Abs(current.g - target.g) > 1e-7f ||
                                Mathf.Abs(current.b - target.b) > 1e-7f ||
                                Mathf.Abs(current.a - target.a) > 1e-7f)
                            {
                                mat.SetColor(propName, target);
                            }
                            break;
                        }

                        case "Float":
                        case "Range":
                            mat.SetFloat(propName, pObj["value"]?.AsFloat(mat.GetFloat(propName)) ?? mat.GetFloat(propName));
                            break;

                        case "Int":
                            mat.SetInteger(propName, pObj["value"]?.AsInt(mat.GetInteger(propName)) ?? mat.GetInteger(propName));
                            break;

                        case "Vector":
                            mat.SetVector(propName, VfxRecipeSchema.DecodeVector4(pObj["value"], mat.GetVector(propName)));
                            break;

                        case "Texture":
                        {
                            if (pObj.TryGetProperty("texture", out JsonValue texRef))
                            {
                                if (VfxRecipeSchema.TryResolveObjectReference(texRef, null, typeof(Texture), out UnityEngine.Object resolvedTex))
                                {
                                    mat.SetTexture(propName, resolvedTex as Texture);
                                }
                                else if (texRef != null && texRef.Kind == JsonValueKind.Object &&
                                         texRef["kind"]?.AsString() != "unsupported")
                                {
                                    warnings.Add($"Could not resolve texture '{propName}' on material '{mat.name}'.");
                                }
                            }

                            if (pObj.TryGetProperty("scale", out JsonValue scaleVal))
                            {
                                mat.SetTextureScale(propName, VfxRecipeSchema.DecodeVector2(scaleVal, Vector2.one));
                            }

                            if (pObj.TryGetProperty("offset", out JsonValue offVal))
                            {
                                mat.SetTextureOffset(propName, VfxRecipeSchema.DecodeVector2(offVal, Vector2.zero));
                            }
                            break;
                        }
                    }
                }
            }
        }

        private static void ApplyNode(
            JsonValue nodeJson,
            HierarchyPathMap hierarchyMap,
            Dictionary<string, Material> modMaterials,
            List<string> warnings)
        {
            if (nodeJson == null || nodeJson.Kind != JsonValueKind.Object) return;

            string nodePath = nodeJson["path"]?.AsString(string.Empty);
            if (string.IsNullOrEmpty(nodePath) || !hierarchyMap.PathToObject.TryGetValue(nodePath, out GameObject go))
            {
                warnings.Add($"Node path '{nodePath}' not found in source Prefab hierarchy; skipped.");
                return;
            }

            if (nodeJson.TryGetProperty("activeSelf", out JsonValue activeVal))
            {
                go.SetActive(activeVal.AsBool(go.activeSelf));
            }

            if (nodeJson.TryGetProperty("layer", out JsonValue layerVal))
            {
                int layer = layerVal.AsInt(go.layer);
                if (layer >= 0 && layer <= 31)
                {
                    go.layer = layer;
                }
            }

            if (nodeJson.TryGetProperty("tag", out JsonValue tagVal))
            {
                string tag = tagVal.AsString();
                if (!string.IsNullOrEmpty(tag))
                {
                    try
                    {
                        go.tag = tag;
                    }
                    catch (UnityException)
                    {
                        warnings.Add($"Tag '{tag}' is not defined in TagManager on node '{nodePath}'.");
                    }
                }
            }

            if (nodeJson.TryGetProperty("transform", out JsonValue trJson) && trJson.Kind == JsonValueKind.Object)
            {
                ApplyTransform(go.transform, trJson);
            }

            JsonValue comps = nodeJson["components"];
            if (comps == null || comps.Kind != JsonValueKind.Object) return;

            if (comps.TryGetProperty("ParticleSystem", out JsonValue psJson))
            {
                ParticleSystem ps = go.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    SerializedPropertyCodec.ImportObject(ps, psJson, hierarchyMap);
                }
            }

            if (comps.TryGetProperty("ParticleSystemRenderer", out JsonValue psrJson))
            {
                ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
                if (psr != null)
                {
                    ApplyParticleSystemRenderer(psr, psrJson, hierarchyMap, modMaterials, warnings);
                }
            }

            if (comps.TryGetProperty("MeshFilter", out JsonValue mfJson))
            {
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf != null && mfJson != null && mfJson.Kind == JsonValueKind.Object &&
                    mfJson.TryGetProperty("sharedMesh", out JsonValue meshRef) &&
                    VfxRecipeSchema.TryResolveObjectReference(meshRef, hierarchyMap, typeof(Mesh), out UnityEngine.Object meshObj))
                {
                    mf.sharedMesh = meshObj as Mesh;
                }
            }

            if (comps.TryGetProperty("MeshRenderer", out JsonValue mrJson))
            {
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    ApplyMeshRenderer(mr, mrJson, modMaterials, warnings);
                }
            }

            if (comps.TryGetProperty("Light", out JsonValue lightJson))
            {
                Light light = go.GetComponent<Light>();
                if (light != null)
                {
                    ApplyLight(light, lightJson);
                }
            }

#if HAS_VFX_GRAPH
            if (comps.TryGetProperty("VisualEffect", out JsonValue vfxJson))
            {
                VisualEffect vfx = go.GetComponent<VisualEffect>();
                if (vfx != null)
                {
                    ApplyVisualEffect(vfx, vfxJson, hierarchyMap, warnings);
                }
            }
#endif
        }

        private static void ApplyTransform(Transform tr, JsonValue trJson)
        {
            if (trJson.TryGetProperty("localPosition", out JsonValue posVal))
            {
                tr.localPosition = VfxRecipeSchema.DecodeVector3(posVal, tr.localPosition);
            }

            bool hasQuat = trJson.TryGetProperty("localRotation", out JsonValue quatVal);
            bool hasEuler = trJson.TryGetProperty("localRotationEuler", out JsonValue eulerVal);
            if (hasQuat && hasEuler)
            {
                Quaternion q = VfxRecipeSchema.DecodeQuaternion(quatVal, tr.localRotation);
                Quaternion qFromEuler = Quaternion.Euler(VfxRecipeSchema.DecodeVector3(eulerVal, tr.localEulerAngles));
                // Prefer Euler when user manually edited localRotationEuler; otherwise keep lossless quaternion
                tr.localRotation = Quaternion.Angle(q, qFromEuler) > 0.05f ? qFromEuler : q;
            }
            else if (hasQuat)
            {
                tr.localRotation = VfxRecipeSchema.DecodeQuaternion(quatVal, tr.localRotation);
            }
            else if (hasEuler)
            {
                tr.localEulerAngles = VfxRecipeSchema.DecodeVector3(eulerVal, tr.localEulerAngles);
            }

            if (trJson.TryGetProperty("localScale", out JsonValue scaleVal))
            {
                tr.localScale = VfxRecipeSchema.DecodeVector3(scaleVal, tr.localScale);
            }
        }

        private static void ApplyParticleSystemRenderer(
            ParticleSystemRenderer psr,
            JsonValue psrJson,
            HierarchyPathMap hierarchyMap,
            Dictionary<string, Material> modMaterials,
            List<string> warnings)
        {
            if (psrJson == null || psrJson.Kind != JsonValueKind.Object) return;

            bool useCustomStreams = true;
            if (psrJson.TryGetProperty("serialized", out JsonValue serJson))
            {
                SerializedPropertyCodec.ImportObject(psr, serJson, hierarchyMap, VfxParamExporter.ParticleRendererSkippedRoots);
                if (serJson != null && serJson.Kind == JsonValueKind.Object &&
                    serJson.TryGetProperty("m_UseCustomVertexStreams", out JsonValue useCustomVal))
                {
                    useCustomStreams = useCustomVal.AsBool(true);
                }
            }

            // Calling SetActiveVertexStreams unconditionally flips m_UseCustomVertexStreams to true in Unity.
            // Only apply custom vertex streams when custom vertex streams are enabled on this renderer.
            if (useCustomStreams &&
                psrJson.TryGetProperty("activeVertexStreams", out JsonValue streamsJson) &&
                streamsJson.Kind == JsonValueKind.Array)
            {
                var streams = new List<ParticleSystemVertexStream>(streamsJson.ArrayItems.Count);
                for (int i = 0; i < streamsJson.ArrayItems.Count; i++)
                {
                    string sName = streamsJson[i].AsString();
                    if (!string.IsNullOrEmpty(sName) && Enum.TryParse(sName, true, out ParticleSystemVertexStream vs))
                    {
                        streams.Add(vs);
                    }
                }

                psr.SetActiveVertexStreams(streams);
            }

            if (psrJson.TryGetProperty("materialRefs", out JsonValue matSlots))
            {
                ApplyMaterialSlots(psr, matSlots, modMaterials, warnings);
            }
        }

        private static void ApplyMeshRenderer(
            MeshRenderer mr,
            JsonValue mrJson,
            Dictionary<string, Material> modMaterials,
            List<string> warnings)
        {
            if (mrJson == null || mrJson.Kind != JsonValueKind.Object) return;

            if (mrJson.TryGetProperty("enabled", out JsonValue en)) mr.enabled = en.AsBool(mr.enabled);
            if (mrJson.TryGetProperty("shadowCastingMode", out JsonValue scm) &&
                Enum.TryParse(scm.AsString(), true, out ShadowCastingMode scmVal))
            {
                mr.shadowCastingMode = scmVal;
            }
            if (mrJson.TryGetProperty("receiveShadows", out JsonValue rs)) mr.receiveShadows = rs.AsBool(mr.receiveShadows);
            if (mrJson.TryGetProperty("lightProbeUsage", out JsonValue lpu) &&
                Enum.TryParse(lpu.AsString(), true, out LightProbeUsage lpuVal))
            {
                mr.lightProbeUsage = lpuVal;
            }
            if (mrJson.TryGetProperty("reflectionProbeUsage", out JsonValue rpu) &&
                Enum.TryParse(rpu.AsString(), true, out ReflectionProbeUsage rpuVal))
            {
                mr.reflectionProbeUsage = rpuVal;
            }
            if (mrJson.TryGetProperty("renderingLayerMask", out JsonValue rlm))
            {
                mr.renderingLayerMask = unchecked((uint)rlm.AsLong(mr.renderingLayerMask));
            }
            if (mrJson.TryGetProperty("sortingLayerName", out JsonValue sln))
            {
                mr.sortingLayerName = sln.AsString(mr.sortingLayerName);
            }
            if (mrJson.TryGetProperty("sortingOrder", out JsonValue so))
            {
                mr.sortingOrder = so.AsInt(mr.sortingOrder);
            }
            if (mrJson.TryGetProperty("motionVectorGenerationMode", out JsonValue mvg) &&
                Enum.TryParse(mvg.AsString(), true, out MotionVectorGenerationMode mvgVal))
            {
                mr.motionVectorGenerationMode = mvgVal;
            }

            if (mrJson.TryGetProperty("materialRefs", out JsonValue matSlots))
            {
                ApplyMaterialSlots(mr, matSlots, modMaterials, warnings);
            }
        }

        private static void ApplyMaterialSlots(
            Renderer renderer,
            JsonValue matSlots,
            Dictionary<string, Material> modMaterials,
            List<string> warnings)
        {
            if (matSlots == null || matSlots.Kind != JsonValueKind.Array) return;

            Material[] existing = renderer.sharedMaterials ?? Array.Empty<Material>();
            var updated = new Material[matSlots.ArrayItems.Count];
            for (int i = 0; i < matSlots.ArrayItems.Count; i++)
            {
                JsonValue slot = matSlots[i];
                if (slot == null || slot.Kind == JsonValueKind.Null)
                {
                    updated[i] = null;
                    continue;
                }

                string kind = slot["kind"]?.AsString(string.Empty);
                if (kind == "materialKey")
                {
                    string key = slot["materialKey"]?.AsString(string.Empty);
                    if (!string.IsNullOrEmpty(key) && modMaterials.TryGetValue(key, out Material modMat))
                    {
                        updated[i] = modMat;
                    }
                    else
                    {
                        updated[i] = i < existing.Length ? existing[i] : null;
                        warnings.Add($"Material key '{key}' not found in imported materials; preserved existing slot {i}.");
                    }
                }
                else
                {
                    // Built-in / unsupported material slot: preserve original reference untouched
                    updated[i] = i < existing.Length ? existing[i] : null;
                }
            }

            renderer.sharedMaterials = updated;
        }

        private static void ApplyLight(Light light, JsonValue lightJson)
        {
            if (lightJson == null || lightJson.Kind != JsonValueKind.Object) return;

            if (lightJson.TryGetProperty("enabled", out JsonValue en)) light.enabled = en.AsBool(light.enabled);
            if (lightJson.TryGetProperty("type", out JsonValue lt) &&
                Enum.TryParse(lt.AsString(), true, out LightType ltVal))
            {
                light.type = ltVal;
            }
            if (lightJson.TryGetProperty("color", out JsonValue col)) light.color = VfxRecipeSchema.DecodeColor(col, light.color);
            if (lightJson.TryGetProperty("intensity", out JsonValue inten)) light.intensity = inten.AsFloat(light.intensity);
            if (lightJson.TryGetProperty("range", out JsonValue rng)) light.range = rng.AsFloat(light.range);
            if (lightJson.TryGetProperty("spotAngle", out JsonValue sa)) light.spotAngle = sa.AsFloat(light.spotAngle);
            if (lightJson.TryGetProperty("innerSpotAngle", out JsonValue isa)) light.innerSpotAngle = isa.AsFloat(light.innerSpotAngle);
            if (lightJson.TryGetProperty("shadows", out JsonValue sh) &&
                Enum.TryParse(sh.AsString(), true, out LightShadows shVal))
            {
                light.shadows = shVal;
            }
            if (lightJson.TryGetProperty("shadowStrength", out JsonValue ss)) light.shadowStrength = ss.AsFloat(light.shadowStrength);
            if (lightJson.TryGetProperty("bounceIntensity", out JsonValue bi)) light.bounceIntensity = bi.AsFloat(light.bounceIntensity);
            if (lightJson.TryGetProperty("cullingMask", out JsonValue cm)) light.cullingMask = cm.AsInt(light.cullingMask);
            if (lightJson.TryGetProperty("renderingLayerMask", out JsonValue rlm)) light.renderingLayerMask = rlm.AsInt(light.renderingLayerMask);
            if (lightJson.TryGetProperty("useColorTemperature", out JsonValue uct)) light.useColorTemperature = uct.AsBool(light.useColorTemperature);
            if (lightJson.TryGetProperty("colorTemperature", out JsonValue ct)) light.colorTemperature = ct.AsFloat(light.colorTemperature);
        }

#if HAS_VFX_GRAPH
        private static void ApplyVisualEffect(
            VisualEffect vfx,
            JsonValue vfxJson,
            HierarchyPathMap hierarchyMap,
            List<string> warnings)
        {
            if (vfxJson == null || vfxJson.Kind != JsonValueKind.Object) return;

            if (vfxJson.TryGetProperty("enabled", out JsonValue en)) vfx.enabled = en.AsBool(vfx.enabled);
            if (vfxJson.TryGetProperty("initialEventName", out JsonValue ev)) vfx.initialEventName = ev.AsString(vfx.initialEventName);
            if (vfxJson.TryGetProperty("startSeed", out JsonValue seed)) vfx.startSeed = unchecked((uint)seed.AsLong(vfx.startSeed));
            if (vfxJson.TryGetProperty("resetSeedOnPlay", out JsonValue rsop)) vfx.resetSeedOnPlay = rsop.AsBool(vfx.resetSeedOnPlay);
            if (vfxJson.TryGetProperty("playRate", out JsonValue pr)) vfx.playRate = pr.AsFloat(vfx.playRate);

            if (vfxJson.TryGetProperty("visualEffectAsset", out JsonValue assetRef) &&
                VfxRecipeSchema.TryResolveObjectReference(assetRef, hierarchyMap, typeof(VisualEffectAsset), out UnityEngine.Object resolvedAsset))
            {
                vfx.visualEffectAsset = resolvedAsset as VisualEffectAsset;
            }

            if (vfxJson.TryGetProperty("exposedProperties", out JsonValue propsObj) &&
                propsObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in propsObj.ObjectItems)
                {
                    string propName = kv.Key;
                    JsonValue entry = kv.Value;
                    if (entry == null || entry.Kind != JsonValueKind.Object) continue;

                    string typeName = entry["type"]?.AsString(string.Empty) ?? string.Empty;
                    JsonValue val = entry["value"];

                    switch (typeName)
                    {
                        case "Single":
                            if (vfx.HasFloat(propName)) vfx.SetFloat(propName, val.AsFloat());
                            break;
                        case "Int32":
                            if (vfx.HasInt(propName)) vfx.SetInt(propName, val.AsInt());
                            break;
                        case "UInt32":
                            if (vfx.HasUInt(propName)) vfx.SetUInt(propName, unchecked((uint)val.AsLong()));
                            break;
                        case "Boolean":
                            if (vfx.HasBool(propName)) vfx.SetBool(propName, val.AsBool());
                            break;
                        case "Vector2":
                            if (vfx.HasVector2(propName)) vfx.SetVector2(propName, VfxRecipeSchema.DecodeVector2(val));
                            break;
                        case "Vector3":
                            if (vfx.HasVector3(propName)) vfx.SetVector3(propName, VfxRecipeSchema.DecodeVector3(val));
                            break;
                        case "Vector4":
                            if (vfx.HasVector4(propName)) vfx.SetVector4(propName, VfxRecipeSchema.DecodeVector4(val));
                            break;
                        case "Color":
                            if (vfx.HasVector4(propName))
                            {
                                Color c = VfxRecipeSchema.DecodeColor(val);
                                vfx.SetVector4(propName, new Vector4(c.r, c.g, c.b, c.a));
                            }
                            break;
                        case "AnimationCurve":
                            if (vfx.HasAnimationCurve(propName)) vfx.SetAnimationCurve(propName, VfxRecipeSchema.DecodeAnimationCurve(val));
                            break;
                        case "Gradient":
                            if (vfx.HasGradient(propName)) vfx.SetGradient(propName, VfxRecipeSchema.DecodeGradient(val));
                            break;
                        case "Texture":
                        case "Texture2D":
                        case "Texture3D":
                        case "Cubemap":
                            if (vfx.HasTexture(propName) &&
                                VfxRecipeSchema.TryResolveObjectReference(val, hierarchyMap, typeof(Texture), out UnityEngine.Object texObj))
                            {
                                vfx.SetTexture(propName, texObj as Texture);
                            }
                            break;
                        case "Mesh":
                            if (vfx.HasMesh(propName) &&
                                VfxRecipeSchema.TryResolveObjectReference(val, hierarchyMap, typeof(Mesh), out UnityEngine.Object meshObj))
                            {
                                vfx.SetMesh(propName, meshObj as Mesh);
                            }
                            break;
                        case "Matrix4x4":
                            if (vfx.HasMatrix4x4(propName) && val != null && val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 16)
                            {
                                var m = new Matrix4x4();
                                for (int idx = 0; idx < 16; idx++) m[idx] = val[idx].AsFloat();
                                vfx.SetMatrix4x4(propName, m);
                            }
                            break;
                        default:
                            warnings.Add($"Skipped VisualEffect property '{propName}' of type '{typeName}'.");
                            break;
                    }
                }
            }
        }
#endif

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "VfxMaterial";
            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = name;
            for (int i = 0; i < invalid.Length; i++)
            {
                cleaned = cleaned.Replace(invalid[i], '_');
            }
            return cleaned;
        }
    }
}
