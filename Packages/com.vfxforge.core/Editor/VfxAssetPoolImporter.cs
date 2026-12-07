using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VFXForge.Editor
{
    /// <summary>
    /// Synchronizes curated Phase 1B CC0/EmberGen assets from vfx-forge/AssetPool/
    /// into Assets/VFXForge/PoolAssets/ with strict BC7/BC5 compression and Linear/sRGB import settings.
    /// </summary>
    public static class VfxAssetPoolImporter
    {
        public const string PoolAssetsRoot = "Assets/VFXForge/PoolAssets";

        private struct AssetCopySpec
        {
            public string srcRelativeToPool;
            public string dstRelativeToAssets;
            public bool isModel;
            public bool isNormalMap;
            public bool sRGB;
            public bool alphaIsTransparency;
            public bool preserveAlpha;
            public bool mipmaps;
            public TextureWrapMode wrapMode;
            public int maxSize;
            public TextureImporterFormat standaloneFormat;
        }

        private static readonly AssetCopySpec[] Specs = new[]
        {
            // 1. EmberGen 2K 6-Way Flipbook: Ground Explosion (Hero: full 2K BC7 fire+alpha, crisp 1K BC7 6-way shading, 512 BC7 temp/mv)
            Tex("02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_6way_rlt.png",    "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_6way_rlt.png",    false, false, false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_6way_bbf.png",    "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_6way_bbf.png",    false, false, false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_fire_alpha.png",  "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_fire_alpha.png",  true,  true,  false, TextureWrapMode.Clamp, 2048, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_temp.png",        "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_temp.png",        false, false, false, TextureWrapMode.Clamp, 512,  TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_mv.png",          "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_mv.png",          false, false, false, TextureWrapMode.Clamp, 512,  TextureImporterFormat.BC7),

            // 2. EmberGen 6-Way Flipbook: Gasoline Explosion (Compact Secondary / Projectile Impact)
            Tex("02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_6way_rlt.png",   "02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_6way_rlt.png",   false, false, false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_6way_bbf.png",   "02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_6way_bbf.png",   false, false, false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_fire_alpha.png", "02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_fire_alpha.png", true,  true,  false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_temp.png",       "02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_temp.png",       false, false, false, TextureWrapMode.Clamp, 512,  TextureImporterFormat.BC7),
            Tex("02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_mv.png",         "02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_mv.png",         false, false, false, TextureWrapMode.Clamp, 512,  TextureImporterFormat.BC7),

            // 3. Base VFX Meshes + 4 CC0 Basalt Debris Rocks
            Mesh("03_Meshes/vfx_mesh_slash_arc_180.obj",      "03_Meshes/vfx_mesh_slash_arc_180.obj"),
            Mesh("03_Meshes/vfx_mesh_slash_arc_240.obj",      "03_Meshes/vfx_mesh_slash_arc_240.obj"),
            Mesh("03_Meshes/vfx_mesh_shield_dome.obj",        "03_Meshes/vfx_mesh_shield_dome.obj"),
            Mesh("03_Meshes/vfx_mesh_beam_cylinder.obj",      "03_Meshes/vfx_mesh_beam_cylinder.obj"),
            Mesh("03_Meshes/vfx_mesh_tornado_cone.obj",       "03_Meshes/vfx_mesh_tornado_cone.obj"),
            Mesh("03_Meshes/vfx_mesh_shockwave_ring.obj",     "03_Meshes/vfx_mesh_shockwave_ring.obj"),
            Mesh("03_Meshes/debris/vfx_debris_basalt_01.obj", "03_Meshes/debris/vfx_debris_basalt_01.obj"),
            Mesh("03_Meshes/debris/vfx_debris_basalt_02.obj", "03_Meshes/debris/vfx_debris_basalt_02.obj"),
            Mesh("03_Meshes/debris/vfx_debris_basalt_03.obj", "03_Meshes/debris/vfx_debris_basalt_03.obj"),
            Mesh("03_Meshes/debris/vfx_debris_basalt_04.obj", "03_Meshes/debris/vfx_debris_basalt_04.obj"),

            // 4. Multi-Archetype Textures (Magic Circles 2K BC7 no-mip, Lightning Strip, Slash Erosion, Noises, Masks)
            Tex("04_Textures/magic_circle/vfx_circle_outer_runes_2k.png",    "04_Textures/magic_circle/vfx_circle_outer_runes_2k.png",    true,  true,  false, TextureWrapMode.Clamp,  2048, TextureImporterFormat.BC7),
            Tex("04_Textures/magic_circle/vfx_circle_inner_sigil_2k.png",    "04_Textures/magic_circle/vfx_circle_inner_sigil_2k.png",    true,  true,  false, TextureWrapMode.Clamp,  2048, TextureImporterFormat.BC7),
            Tex("04_Textures/magic_circle/vfx_circle_energy_erosion_1k.png", "04_Textures/magic_circle/vfx_circle_energy_erosion_1k.png", false, false, false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes/vfx_lightning_strip_4x1_1k.png",     "04_Textures/archetypes/vfx_lightning_strip_4x1_1k.png",     false, false, false, TextureWrapMode.Clamp,  1024, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png",  "04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png",  false, false, false, TextureWrapMode.Clamp,  1024, TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_mask_hex_shield_1k.png",                    "04_Textures/vfx_mask_hex_shield_1k.png",                    false, false, false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_mask_magic_ring_1k.png",                    "04_Textures/vfx_mask_magic_ring_1k.png",                    false, false, false, TextureWrapMode.Clamp,  512,  TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_mask_slash_streak_1k.png",                  "04_Textures/vfx_mask_slash_streak_1k.png",                  false, false, false, TextureWrapMode.Clamp,  512,  TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_mask_soft_radial_glow_512.png",             "04_Textures/vfx_mask_soft_radial_glow_512.png",             false, false, false, TextureWrapMode.Clamp,  512,  TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_noise_domain_warp_1k.png",                  "04_Textures/vfx_noise_domain_warp_1k.png",                  false, false, false, TextureWrapMode.Repeat, 512,  TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_noise_perlin_fbm_1k.png",                   "04_Textures/vfx_noise_perlin_fbm_1k.png",                   false, false, false, TextureWrapMode.Repeat, 512,  TextureImporterFormat.BC7),
            Tex("04_Textures/vfx_noise_voronoi_caustics_1k.png",             "04_Textures/vfx_noise_voronoi_caustics_1k.png",             false, false, false, TextureWrapMode.Repeat, 512,  TextureImporterFormat.BC7),

            // 5. Organic Ground Crater Decal PBR Set (BC7/BC5 compressed for <= 24MB single-skill budget)
            Tex("05_Decals/vfx_decal_crater_albedo_alpha_2k.png", "05_Decals/vfx_decal_crater_albedo_alpha_2k.png", true,  true,  false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Tex("05_Decals/vfx_decal_crater_emissive_2k.png",     "05_Decals/vfx_decal_crater_emissive_2k.png",     true,  false, false, TextureWrapMode.Clamp, 1024, TextureImporterFormat.BC7),
            Norm("05_Decals/vfx_decal_crater_normal_2k.png",      "05_Decals/vfx_decal_crater_normal_2k.png",       1024),

            // 6. Curated CC0 Kenney High-Contrast Sparks & Flares (Transparent PNGs)
            Tex("01_RawCC0/kenney_particles/extracted/PNG (Transparent)/spark_01.png",  "01_RawCC0/kenney_particles/spark_01.png",  true, true, true, TextureWrapMode.Clamp, 256, TextureImporterFormat.BC7),
            Tex("01_RawCC0/kenney_particles/extracted/PNG (Transparent)/spark_05.png",  "01_RawCC0/kenney_particles/spark_05.png",  true, true, true, TextureWrapMode.Clamp, 256, TextureImporterFormat.BC7),
            Tex("01_RawCC0/kenney_particles/extracted/PNG (Transparent)/star_07.png",   "01_RawCC0/kenney_particles/star_07.png",   true, true, true, TextureWrapMode.Clamp, 256, TextureImporterFormat.BC7),
            Tex("01_RawCC0/kenney_particles/extracted/PNG (Transparent)/flare_01.png",  "01_RawCC0/kenney_particles/flare_01.png",  true, true, true, TextureWrapMode.Clamp, 256, TextureImporterFormat.BC7),
            Tex("01_RawCC0/kenney_particles/extracted/PNG (Transparent)/circle_05.png", "01_RawCC0/kenney_particles/circle_05.png", true, true, true, TextureWrapMode.Clamp, 256, TextureImporterFormat.BC7),

            // 7. M1-B Archetypes 5 & 6 Low-Poly Meshes (4 OBJs, 240-360 tris each)
            Mesh("03_Meshes/archetypes_5_6/vfx_mesh_tornado_outer_shell.obj", "03_Meshes/archetypes_5_6/vfx_mesh_tornado_outer_shell.obj"),
            Mesh("03_Meshes/archetypes_5_6/vfx_mesh_portal_ring.obj",         "03_Meshes/archetypes_5_6/vfx_mesh_portal_ring.obj"),
            Mesh("03_Meshes/archetypes_5_6/vfx_mesh_status_shell.obj",        "03_Meshes/archetypes_5_6/vfx_mesh_status_shell.obj"),
            Mesh("03_Meshes/archetypes_5_6/vfx_mesh_pillar_flared.obj",       "03_Meshes/archetypes_5_6/vfx_mesh_pillar_flared.obj"),

            // 8. M1-B Archetypes 5 & 6 Seamless 1K/2K Textures (7 PNGs, BC7, strict Linear/sRGB + preserved RGBA feathering)
            TexLinearRGBA("04_Textures/archetypes_5_6/vfx_tornado_swirl_1k.png",       "04_Textures/archetypes_5_6/vfx_tornado_swirl_1k.png",       false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            TexLinearRGBA("04_Textures/archetypes_5_6/vfx_toxic_mist_loop_1k.png",     "04_Textures/archetypes_5_6/vfx_toxic_mist_loop_1k.png",     false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes_5_6/vfx_water_caustic_ripple_1k.png",          "04_Textures/archetypes_5_6/vfx_water_caustic_ripple_1k.png", false, false, false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes_5_6/vfx_portal_vortex_2k.png",                 "04_Textures/archetypes_5_6/vfx_portal_vortex_2k.png",        true,  true,  false, TextureWrapMode.Clamp,  2048, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes_5_6/vfx_portal_rim_runes_2k.png",              "04_Textures/archetypes_5_6/vfx_portal_rim_runes_2k.png",     true,  true,  false, TextureWrapMode.Clamp,  2048, TextureImporterFormat.BC7),
            Tex("04_Textures/archetypes_5_6/vfx_status_dissolve_1k.png",               "04_Textures/archetypes_5_6/vfx_status_dissolve_1k.png",      false, false, false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
            TexLinearRGBA("04_Textures/archetypes_5_6/vfx_pillar_beam_1k.png",         "04_Textures/archetypes_5_6/vfx_pillar_beam_1k.png",         false, TextureWrapMode.Repeat, 1024, TextureImporterFormat.BC7),
        };

        private static AssetCopySpec Tex(string src, string dst, bool srgb, bool alphaTrans, bool mip, TextureWrapMode wrap, int maxSize, TextureImporterFormat fmt)
        {
            return new AssetCopySpec
            {
                srcRelativeToPool = src,
                dstRelativeToAssets = dst,
                isModel = false,
                isNormalMap = false,
                sRGB = srgb,
                alphaIsTransparency = alphaTrans,
                preserveAlpha = alphaTrans,
                mipmaps = mip,
                wrapMode = wrap,
                maxSize = maxSize,
                standaloneFormat = fmt
            };
        }

        private static AssetCopySpec TexLinearRGBA(string src, string dst, bool mip, TextureWrapMode wrap, int maxSize, TextureImporterFormat fmt)
        {
            return new AssetCopySpec
            {
                srcRelativeToPool = src,
                dstRelativeToAssets = dst,
                isModel = false,
                isNormalMap = false,
                sRGB = false,
                alphaIsTransparency = false,
                preserveAlpha = true,
                mipmaps = mip,
                wrapMode = wrap,
                maxSize = maxSize,
                standaloneFormat = fmt
            };
        }

        private static AssetCopySpec Norm(string src, string dst, int maxSize)
        {
            return new AssetCopySpec
            {
                srcRelativeToPool = src,
                dstRelativeToAssets = dst,
                isModel = false,
                isNormalMap = true,
                sRGB = false,
                alphaIsTransparency = false,
                mipmaps = false,
                wrapMode = TextureWrapMode.Clamp,
                maxSize = maxSize,
                standaloneFormat = TextureImporterFormat.BC5
            };
        }

        private static AssetCopySpec Mesh(string src, string dst)
        {
            return new AssetCopySpec
            {
                srcRelativeToPool = src,
                dstRelativeToAssets = dst,
                isModel = true
            };
        }

        [MenuItem("VFX-Forge/Phase 2B/Sync & Compress AssetPool")]
        public static void ImportAllPoolAssets()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string forgeRoot = Directory.GetParent(projectRoot).FullName;
            string sourcePoolRoot = Path.Combine(forgeRoot, "AssetPool");

            if (!Directory.Exists(sourcePoolRoot))
            {
                throw new DirectoryNotFoundException($"[VfxAssetPoolImporter] AssetPool not found at: {sourcePoolRoot}");
            }

            int copied = 0;
            int missing = 0;
            var importedPaths = new List<string>(Specs.Length);

            for (int i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                string srcFull = Path.Combine(sourcePoolRoot, spec.srcRelativeToPool.Replace('/', Path.DirectorySeparatorChar));
                string dstAssetPath = $"{PoolAssetsRoot}/{spec.dstRelativeToAssets}";
                string dstFull = Path.Combine(projectRoot, dstAssetPath.Replace('/', Path.DirectorySeparatorChar));

                if (!File.Exists(srcFull))
                {
                    Debug.LogError($"[VfxAssetPoolImporter] Missing source asset: {srcFull}");
                    missing++;
                    continue;
                }

                string dstDir = Path.GetDirectoryName(dstFull);
                if (!string.IsNullOrEmpty(dstDir))
                {
                    Directory.CreateDirectory(dstDir);
                }

                bool needCopy = !File.Exists(dstFull);
                if (!needCopy)
                {
                    var srcInfo = new FileInfo(srcFull);
                    var dstInfo = new FileInfo(dstFull);
                    if (srcInfo.Length != dstInfo.Length || srcInfo.LastWriteTimeUtc > dstInfo.LastWriteTimeUtc)
                    {
                        needCopy = true;
                    }
                }

                if (needCopy)
                {
                    File.Copy(srcFull, dstFull, true);
                    copied++;
                }

                importedPaths.Add(dstAssetPath);
            }

            if (copied > 0)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            int configured = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < Specs.Length; i++)
                {
                    var spec = Specs[i];
                    string dstAssetPath = $"{PoolAssetsRoot}/{spec.dstRelativeToAssets}";
                    var importer = AssetImporter.GetAtPath(dstAssetPath);
                    if (importer == null)
                    {
                        AssetDatabase.ImportAsset(dstAssetPath, ImportAssetOptions.ForceSynchronousImport);
                        importer = AssetImporter.GetAtPath(dstAssetPath);
                    }
                    if (importer == null) continue;

                    if (spec.isModel && importer is ModelImporter mi)
                    {
                        if (ConfigureModelImporter(mi))
                        {
                            mi.SaveAndReimport();
                            configured++;
                        }
                    }
                    else if (!spec.isModel && importer is TextureImporter ti)
                    {
                        if (ConfigureTextureImporter(ti, spec))
                        {
                            ti.SaveAndReimport();
                            configured++;
                        }
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Debug.Log($"[VfxAssetPoolImporter] Sync complete: total={Specs.Length}, copied={copied}, reconfigured={configured}, missing={missing}");
        }

        private static bool ConfigureModelImporter(ModelImporter mi)
        {
            bool dirty = false;
            if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
            if (mi.importCameras) { mi.importCameras = false; dirty = true; }
            if (mi.importLights) { mi.importLights = false; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }
            if (mi.importNormals != ModelImporterNormals.Calculate)
            {
                mi.importNormals = ModelImporterNormals.Calculate;
                dirty = true;
            }
            if (mi.meshCompression != ModelImporterMeshCompression.Low)
            {
                mi.meshCompression = ModelImporterMeshCompression.Low;
                dirty = true;
            }
            return dirty;
        }

        private static bool ConfigureTextureImporter(TextureImporter ti, AssetCopySpec spec)
        {
            bool dirty = false;

            TextureImporterType targetType = spec.isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != targetType) { ti.textureType = targetType; dirty = true; }

            if (!spec.isNormalMap)
            {
                if (ti.sRGBTexture != spec.sRGB) { ti.sRGBTexture = spec.sRGB; dirty = true; }
                TextureImporterAlphaSource alphaSrc = (spec.alphaIsTransparency || spec.preserveAlpha)
                    ? TextureImporterAlphaSource.FromInput
                    : TextureImporterAlphaSource.None;
                if (ti.alphaSource != alphaSrc) { ti.alphaSource = alphaSrc; dirty = true; }
                if (ti.alphaIsTransparency != spec.alphaIsTransparency) { ti.alphaIsTransparency = spec.alphaIsTransparency; dirty = true; }
            }

            if (ti.mipmapEnabled != spec.mipmaps) { ti.mipmapEnabled = spec.mipmaps; dirty = true; }
            if (ti.wrapMode != spec.wrapMode) { ti.wrapMode = spec.wrapMode; dirty = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (ti.maxTextureSize != spec.maxSize) { ti.maxTextureSize = spec.maxSize; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            var standalone = ti.GetPlatformTextureSettings("Standalone");
            if (!standalone.overridden ||
                standalone.maxTextureSize != spec.maxSize ||
                standalone.format != spec.standaloneFormat ||
                standalone.compressionQuality != 75)
            {
                standalone.name = "Standalone";
                standalone.overridden = true;
                standalone.maxTextureSize = spec.maxSize;
                standalone.format = spec.standaloneFormat;
                standalone.compressionQuality = 75;
                ti.SetPlatformTextureSettings(standalone);
                dirty = true;
            }

            return dirty;
        }

        public static string GetAssetPath(string relativeInsidePoolAssets)
        {
            return $"{PoolAssetsRoot}/{relativeInsidePoolAssets}";
        }
    }
}
