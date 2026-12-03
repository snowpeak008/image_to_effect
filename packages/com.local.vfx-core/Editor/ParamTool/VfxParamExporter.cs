using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if HAS_VFX_GRAPH
using UnityEngine.VFX;
#endif

namespace Local.VfxCore.Editor.ParamTool
{
    public sealed class VfxExportResult
    {
        public string SourcePrefabPath { get; set; }
        public string OutputJsonPath { get; set; }
        public JsonValue Document { get; set; }
        public string JsonText { get; set; }
        public int NodeCount { get; set; }
        public int MaterialCount { get; set; }
        public int UnsupportedCount { get; set; }
    }

    /// <summary>
    /// Exports a Unity 6 VFX Prefab into a deterministic JSON recipe capturing:
    /// - Complete hierarchy path (Root/Child[1]/Leaf), Transform, activeSelf, layer, tag
    /// - ParticleSystem full SerializedObject modules (incl. CustomDataModule, Curves, Gradients, MinMaxCurves)
    /// - ParticleSystemRenderer settings, Custom Vertex Streams, Mesh & Material refs
    /// - MeshFilter & MeshRenderer settings
    /// - Material full shader properties (HDR Color, Float, Range, Int, Vector, Texture+ST, Keywords, RenderQueue)
    /// - Light component settings
    /// - Optional VisualEffect (#if HAS_VFX_GRAPH) exposed properties
    /// - Explicit unsupported list for built-in/runtime non-roundtrippable references
    /// </summary>
    public static class VfxParamExporter
    {
        internal static readonly HashSet<string> ParticleRendererSkippedRoots = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_Materials"
        };

        public static VfxExportResult ExportPrefabToFile(string prefabAssetPath, string outputJsonPath)
        {
            VfxExportResult result = ExportPrefab(prefabAssetPath);
            if (!string.IsNullOrWhiteSpace(outputJsonPath))
            {
                string dir = Path.GetDirectoryName(outputJsonPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(outputJsonPath, result.JsonText, new UTF8Encoding(false));
                result.OutputJsonPath = outputJsonPath;
            }

            return result;
        }

        public static VfxExportResult ExportPrefab(string prefabAssetPath)
        {
            string normalizedPath = VfxRecipeSchema.NormalizeAssetPath(prefabAssetPath);
            if (string.IsNullOrEmpty(normalizedPath))
            {
                throw new ArgumentException("Prefab asset path cannot be empty.", nameof(prefabAssetPath));
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(normalizedPath);
            if (prefabRoot == null)
            {
                throw new FileNotFoundException($"Could not load Prefab at '{normalizedPath}'.", normalizedPath);
            }

            try
            {
                string prefabGuid = AssetDatabase.AssetPathToGUID(normalizedPath);
                var hierarchyMap = HierarchyPathMap.Build(prefabRoot);
                var unsupported = new List<UnsupportedFieldRecord>();
                var materialRegistry = new MaterialRegistry();

                var doc = JsonValue.CreateObject();
                doc["schemaVersion"] = JsonValue.FromString(VfxRecipeSchema.SchemaVersion);

                var meta = JsonValue.CreateObject();
                meta["sourcePrefabPath"] = JsonValue.FromString(normalizedPath);
                meta["sourcePrefabGuid"] = JsonValue.FromString(prefabGuid ?? string.Empty);
                meta["unityVersion"] = JsonValue.FromString(Application.unityVersion);
                doc["meta"] = meta;

                var nodesArr = JsonValue.CreateArray();
                for (int i = 0; i < hierarchyMap.OrderedObjects.Count; i++)
                {
                    GameObject go = hierarchyMap.OrderedObjects[i];
                    string nodePath = hierarchyMap.ObjectToPath[go];
                    nodesArr.Add(ExportNode(go, nodePath, hierarchyMap, materialRegistry, unsupported));
                }

                doc["nodes"] = nodesArr;
                doc["materials"] = materialRegistry.ExportMaterialsObject(unsupported);

                VfxRecipeSchema.SortUnsupportedDeterministic(unsupported);
                var unsupportedArr = JsonValue.CreateArray();
                for (int i = 0; i < unsupported.Count; i++)
                {
                    unsupportedArr.Add(unsupported[i].ToJson());
                }

                doc["unsupported"] = unsupportedArr;

                string jsonText = DeterministicJson.Serialize(doc, true);
                return new VfxExportResult
                {
                    SourcePrefabPath = normalizedPath,
                    Document = doc,
                    JsonText = jsonText,
                    NodeCount = hierarchyMap.OrderedObjects.Count,
                    MaterialCount = materialRegistry.Count,
                    UnsupportedCount = unsupported.Count
                };
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static JsonValue ExportNode(
            GameObject go,
            string nodePath,
            HierarchyPathMap hierarchyMap,
            MaterialRegistry materialRegistry,
            List<UnsupportedFieldRecord> unsupported)
        {
            var node = JsonValue.CreateObject();
            node["path"] = JsonValue.FromString(nodePath);
            node["name"] = JsonValue.FromString(go.name);
            node["activeSelf"] = JsonValue.FromBool(go.activeSelf);
            node["layer"] = JsonValue.FromInt(go.layer);
            node["layerName"] = JsonValue.FromString(LayerMask.LayerToName(go.layer) ?? string.Empty);
            node["tag"] = JsonValue.FromString(go.tag ?? "Untagged");

            Transform tr = go.transform;
            var trObj = JsonValue.CreateObject();
            trObj["localPosition"] = VfxRecipeSchema.EncodeVector3(tr.localPosition);
            trObj["localRotation"] = VfxRecipeSchema.EncodeQuaternion(tr.localRotation);
            trObj["localRotationEuler"] = VfxRecipeSchema.EncodeVector3(tr.localEulerAngles);
            trObj["localScale"] = VfxRecipeSchema.EncodeVector3(tr.localScale);
            node["transform"] = trObj;

            var components = JsonValue.CreateObject();

            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                components["ParticleSystem"] = SerializedPropertyCodec.ExportObject(
                    ps, hierarchyMap, nodePath, "ParticleSystem", unsupported);
            }

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                components["ParticleSystemRenderer"] = ExportParticleSystemRenderer(
                    psr, hierarchyMap, nodePath, materialRegistry, unsupported);
            }

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf != null)
            {
                var mfObj = JsonValue.CreateObject();
                mfObj["sharedMesh"] = VfxRecipeSchema.EncodeObjectReference(
                    mf.sharedMesh, hierarchyMap, nodePath, "MeshFilter", "sharedMesh", unsupported);
                components["MeshFilter"] = mfObj;
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                components["MeshRenderer"] = ExportMeshRenderer(
                    mr, nodePath, materialRegistry, unsupported);
            }

            Light light = go.GetComponent<Light>();
            if (light != null)
            {
                components["Light"] = ExportLight(light);
            }

#if HAS_VFX_GRAPH
            VisualEffect vfx = go.GetComponent<VisualEffect>();
            if (vfx != null)
            {
                components["VisualEffect"] = ExportVisualEffect(
                    vfx, hierarchyMap, nodePath, unsupported);
            }
#endif

            node["components"] = components;
            return node;
        }

        private static JsonValue ExportParticleSystemRenderer(
            ParticleSystemRenderer psr,
            HierarchyPathMap hierarchyMap,
            string nodePath,
            MaterialRegistry materialRegistry,
            List<UnsupportedFieldRecord> unsupported)
        {
            var obj = JsonValue.CreateObject();
            obj["serialized"] = SerializedPropertyCodec.ExportObject(
                psr,
                hierarchyMap,
                nodePath,
                "ParticleSystemRenderer",
                unsupported,
                ParticleRendererSkippedRoots);

            // Explicit Custom Vertex Streams for frameless shader CustomData1/2 workflows
            var streams = new List<ParticleSystemVertexStream>();
            psr.GetActiveVertexStreams(streams);
            var streamsArr = JsonValue.CreateArray();
            for (int i = 0; i < streams.Count; i++)
            {
                streamsArr.Add(JsonValue.FromString(streams[i].ToString()));
            }
            obj["activeVertexStreams"] = streamsArr;

            // Material slots (slot 0 = main material, slot 1 = trail material when present)
            obj["materialRefs"] = ExportMaterialSlots(
                psr.sharedMaterials, nodePath, "ParticleSystemRenderer", materialRegistry, unsupported);

            return obj;
        }

        private static JsonValue ExportMeshRenderer(
            MeshRenderer mr,
            string nodePath,
            MaterialRegistry materialRegistry,
            List<UnsupportedFieldRecord> unsupported)
        {
            var obj = JsonValue.CreateObject();
            obj["enabled"] = JsonValue.FromBool(mr.enabled);
            obj["shadowCastingMode"] = JsonValue.FromString(mr.shadowCastingMode.ToString());
            obj["receiveShadows"] = JsonValue.FromBool(mr.receiveShadows);
            obj["lightProbeUsage"] = JsonValue.FromString(mr.lightProbeUsage.ToString());
            obj["reflectionProbeUsage"] = JsonValue.FromString(mr.reflectionProbeUsage.ToString());
            obj["renderingLayerMask"] = JsonValue.FromLong(mr.renderingLayerMask);
            obj["sortingLayerName"] = JsonValue.FromString(mr.sortingLayerName ?? "Default");
            obj["sortingOrder"] = JsonValue.FromInt(mr.sortingOrder);
            obj["motionVectorGenerationMode"] = JsonValue.FromString(mr.motionVectorGenerationMode.ToString());
            obj["materialRefs"] = ExportMaterialSlots(
                mr.sharedMaterials, nodePath, "MeshRenderer", materialRegistry, unsupported);
            return obj;
        }

        private static JsonValue ExportLight(Light light)
        {
            var obj = JsonValue.CreateObject();
            obj["enabled"] = JsonValue.FromBool(light.enabled);
            obj["type"] = JsonValue.FromString(light.type.ToString());
            obj["color"] = VfxRecipeSchema.EncodeColor(light.color);
            obj["intensity"] = JsonValue.FromFloat(light.intensity);
            obj["range"] = JsonValue.FromFloat(light.range);
            obj["spotAngle"] = JsonValue.FromFloat(light.spotAngle);
            obj["innerSpotAngle"] = JsonValue.FromFloat(light.innerSpotAngle);
            obj["shadows"] = JsonValue.FromString(light.shadows.ToString());
            obj["shadowStrength"] = JsonValue.FromFloat(light.shadowStrength);
            obj["bounceIntensity"] = JsonValue.FromFloat(light.bounceIntensity);
            obj["cullingMask"] = JsonValue.FromInt(light.cullingMask);
            obj["renderingLayerMask"] = JsonValue.FromInt(light.renderingLayerMask);
            obj["useColorTemperature"] = JsonValue.FromBool(light.useColorTemperature);
            obj["colorTemperature"] = JsonValue.FromFloat(light.colorTemperature);
            return obj;
        }

#if HAS_VFX_GRAPH
        private static JsonValue ExportVisualEffect(
            VisualEffect vfx,
            HierarchyPathMap hierarchyMap,
            string nodePath,
            List<UnsupportedFieldRecord> unsupported)
        {
            var obj = JsonValue.CreateObject();
            obj["enabled"] = JsonValue.FromBool(vfx.enabled);
            obj["initialEventName"] = JsonValue.FromString(vfx.initialEventName ?? "OnPlay");
            obj["startSeed"] = JsonValue.FromLong(vfx.startSeed);
            obj["resetSeedOnPlay"] = JsonValue.FromBool(vfx.resetSeedOnPlay);
            obj["playRate"] = JsonValue.FromFloat(vfx.playRate);
            obj["visualEffectAsset"] = VfxRecipeSchema.EncodeObjectReference(
                vfx.visualEffectAsset, hierarchyMap, nodePath, "VisualEffect", "visualEffectAsset", unsupported);

            var propsObj = JsonValue.CreateObject();
            if (vfx.visualEffectAsset != null)
            {
                var exposed = new List<VFXExposedProperty>();
                vfx.visualEffectAsset.GetExposedProperties(exposed);
                for (int i = 0; i < exposed.Count; i++)
                {
                    VFXExposedProperty ep = exposed[i];
                    string propName = ep.name;
                    Type valType = ep.type;
                    var entry = JsonValue.CreateObject();
                    entry["type"] = JsonValue.FromString(valType != null ? valType.Name : "Unknown");

                    if (valType == typeof(float))
                    {
                        entry["value"] = JsonValue.FromFloat(vfx.GetFloat(propName));
                    }
                    else if (valType == typeof(int))
                    {
                        entry["value"] = JsonValue.FromInt(vfx.GetInt(propName));
                    }
                    else if (valType == typeof(uint))
                    {
                        entry["value"] = JsonValue.FromLong(vfx.GetUInt(propName));
                    }
                    else if (valType == typeof(bool))
                    {
                        entry["value"] = JsonValue.FromBool(vfx.GetBool(propName));
                    }
                    else if (valType == typeof(Vector2))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeVector2(vfx.GetVector2(propName));
                    }
                    else if (valType == typeof(Vector3))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeVector3(vfx.GetVector3(propName));
                    }
                    else if (valType == typeof(Vector4))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeVector4(vfx.GetVector4(propName));
                    }
                    else if (valType == typeof(Color))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeColor(vfx.GetVector4(propName));
                    }
                    else if (valType == typeof(AnimationCurve))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeAnimationCurve(vfx.GetAnimationCurve(propName));
                    }
                    else if (valType == typeof(Gradient))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeGradient(vfx.GetGradient(propName));
                    }
                    else if (valType == typeof(Texture) || valType == typeof(Texture2D) ||
                             valType == typeof(Texture3D) || valType == typeof(Cubemap))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeObjectReference(
                            vfx.GetTexture(propName), hierarchyMap, nodePath, "VisualEffect", propName, unsupported);
                    }
                    else if (valType == typeof(Mesh))
                    {
                        entry["value"] = VfxRecipeSchema.EncodeObjectReference(
                            vfx.GetMesh(propName), hierarchyMap, nodePath, "VisualEffect", propName, unsupported);
                    }
                    else if (valType == typeof(Matrix4x4))
                    {
                        Matrix4x4 m = vfx.GetMatrix4x4(propName);
                        var mArr = JsonValue.CreateArray();
                        for (int idx = 0; idx < 16; idx++)
                        {
                            mArr.Add(JsonValue.FromFloat(m[idx]));
                        }
                        entry["value"] = mArr;
                    }
                    else
                    {
                        unsupported.Add(new UnsupportedFieldRecord
                        {
                            NodePath = nodePath,
                            Component = "VisualEffect",
                            PropertyPath = propName,
                            Reason = $"Unsupported VisualEffect exposed property type '{valType?.FullName ?? "null"}'.",
                            RawValue = propName
                        });
                        continue;
                    }

                    propsObj[propName] = entry;
                }
            }

            obj["exposedProperties"] = propsObj;
            return obj;
        }
#endif

        private static JsonValue ExportMaterialSlots(
            Material[] sharedMaterials,
            string nodePath,
            string componentName,
            MaterialRegistry materialRegistry,
            List<UnsupportedFieldRecord> unsupported)
        {
            var slots = JsonValue.CreateArray();
            if (sharedMaterials == null) return slots;

            for (int i = 0; i < sharedMaterials.Length; i++)
            {
                Material mat = sharedMaterials[i];
                if (mat == null)
                {
                    slots.Add(JsonValue.Null);
                    continue;
                }

                string matKey = materialRegistry.Register(mat, nodePath, componentName, $"m_Materials[{i}]", unsupported);
                if (string.IsNullOrEmpty(matKey))
                {
                    var unres = JsonValue.CreateObject();
                    unres["kind"] = JsonValue.FromString("unsupported");
                    unres["name"] = JsonValue.FromString(mat.name);
                    unres["rawPath"] = JsonValue.FromString(AssetDatabase.GetAssetPath(mat) ?? string.Empty);
                    slots.Add(unres);
                }
                else
                {
                    var mRef = JsonValue.CreateObject();
                    mRef["kind"] = JsonValue.FromString("materialKey");
                    mRef["materialKey"] = JsonValue.FromString(matKey);
                    slots.Add(mRef);
                }
            }

            return slots;
        }

        private sealed class MaterialRegistry
        {
            private readonly Dictionary<Material, string> _matToKey = new Dictionary<Material, string>();
            private readonly SortedDictionary<string, MaterialEntry> _entries = new SortedDictionary<string, MaterialEntry>(StringComparer.Ordinal);

            public int Count => _entries.Count;

            private sealed class MaterialEntry
            {
                public Material Material;
                public string AssetPath;
                public string Guid;
            }

            public string Register(
                Material mat,
                string nodePath,
                string componentName,
                string propertyPath,
                List<UnsupportedFieldRecord> unsupported)
            {
                if (_matToKey.TryGetValue(mat, out string existingKey))
                {
                    return existingKey;
                }

                if (!VfxRecipeSchema.IsProjectPersistentAsset(mat, out string assetPath, out string guid))
                {
                    string rawPath = AssetDatabase.GetAssetPath(mat);
                    unsupported.Add(new UnsupportedFieldRecord
                    {
                        NodePath = nodePath,
                        Component = componentName,
                        PropertyPath = propertyPath,
                        Reason = "Built-in or runtime Material has no project asset path; preserved as-is without _mod clone.",
                        RawValue = $"Material:{mat.name} ({rawPath})"
                    });
                    return null;
                }

                // Stable logical key uses canonical path stripped of _mod suffix so round-trip diffs stay clean
                string canonicalPath = VfxRecipeSchema.StripModSuffixFromStem(assetPath);
                string key = canonicalPath;
                int disambig = 1;
                while (_entries.ContainsKey(key) && _entries[key].Material != mat)
                {
                    key = $"{canonicalPath}#{disambig++}";
                }

                _matToKey[mat] = key;
                _entries[key] = new MaterialEntry
                {
                    Material = mat,
                    AssetPath = assetPath,
                    Guid = guid
                };
                return key;
            }

            public JsonValue ExportMaterialsObject(List<UnsupportedFieldRecord> unsupported)
            {
                var root = JsonValue.CreateObject();
                foreach (var kv in _entries)
                {
                    root[kv.Key] = ExportMaterial(kv.Key, kv.Value, unsupported);
                }

                return root;
            }

            private static JsonValue ExportMaterial(
                string materialKey,
                MaterialEntry entry,
                List<UnsupportedFieldRecord> unsupported)
            {
                Material mat = entry.Material;
                Shader shader = mat.shader;

                var obj = JsonValue.CreateObject();
                obj["name"] = JsonValue.FromString(mat.name);
                obj["originalAssetPath"] = JsonValue.FromString(entry.AssetPath);
                obj["originalGuid"] = JsonValue.FromString(entry.Guid);
                obj["shaderName"] = JsonValue.FromString(shader != null ? shader.name : string.Empty);
                obj["renderQueue"] = JsonValue.FromInt(mat.renderQueue);
                obj["enableInstancing"] = JsonValue.FromBool(mat.enableInstancing);
                obj["doubleSidedGI"] = JsonValue.FromBool(mat.doubleSidedGI);
                obj["globalIlluminationFlags"] = JsonValue.FromString(mat.globalIlluminationFlags.ToString());

                // Deterministic sorted local keywords
                string[] rawKeywords = mat.shaderKeywords ?? Array.Empty<string>();
                var sortedKeywords = new List<string>(rawKeywords.Length);
                for (int i = 0; i < rawKeywords.Length; i++)
                {
                    if (!string.IsNullOrEmpty(rawKeywords[i]))
                    {
                        sortedKeywords.Add(rawKeywords[i]);
                    }
                }
                sortedKeywords.Sort(StringComparer.Ordinal);
                var kwArr = JsonValue.CreateArray();
                for (int i = 0; i < sortedKeywords.Count; i++)
                {
                    kwArr.Add(JsonValue.FromString(sortedKeywords[i]));
                }
                obj["keywords"] = kwArr;

                // All shader properties via Unity 6 Shader API
                var propsObj = JsonValue.CreateObject();
                if (shader != null)
                {
                    int propCount = shader.GetPropertyCount();
                    for (int i = 0; i < propCount; i++)
                    {
                        string propName = shader.GetPropertyName(i);
                        ShaderPropertyType propType = shader.GetPropertyType(i);
                        var pObj = JsonValue.CreateObject();
                        pObj["type"] = JsonValue.FromString(propType.ToString());

                        switch (propType)
                        {
                            case ShaderPropertyType.Color:
                                pObj["value"] = VfxRecipeSchema.EncodeColor(mat.GetColor(propName));
                                ShaderPropertyFlags flags = shader.GetPropertyFlags(i);
                                pObj["hdr"] = JsonValue.FromBool((flags & ShaderPropertyFlags.HDR) != 0);
                                break;

                            case ShaderPropertyType.Float:
                                pObj["value"] = JsonValue.FromFloat(mat.GetFloat(propName));
                                break;

                            case ShaderPropertyType.Range:
                                Vector2 rangeLimits = shader.GetPropertyRangeLimits(i);
                                pObj["value"] = JsonValue.FromFloat(mat.GetFloat(propName));
                                pObj["min"] = JsonValue.FromFloat(rangeLimits.x);
                                pObj["max"] = JsonValue.FromFloat(rangeLimits.y);
                                break;

                            case ShaderPropertyType.Int:
                                pObj["value"] = JsonValue.FromInt(mat.GetInteger(propName));
                                break;

                            case ShaderPropertyType.Vector:
                                pObj["value"] = VfxRecipeSchema.EncodeVector4(mat.GetVector(propName));
                                break;

                            case ShaderPropertyType.Texture:
                            {
                                Texture tex = mat.GetTexture(propName);
                                pObj["texture"] = VfxRecipeSchema.EncodeObjectReference(
                                    tex, null, $"material:{materialKey}", "Material", propName, unsupported);
                                pObj["scale"] = VfxRecipeSchema.EncodeVector2(mat.GetTextureScale(propName));
                                pObj["offset"] = VfxRecipeSchema.EncodeVector2(mat.GetTextureOffset(propName));
                                break;
                            }
                        }

                        propsObj[propName] = pObj;
                    }
                }

                obj["properties"] = propsObj;
                return obj;
            }
        }
    }
}
