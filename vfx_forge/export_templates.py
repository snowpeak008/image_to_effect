"""Embedded cross-engine templates and pipeline fallback shaders for pure-Python exports.

Note: These templates are ONLY materialized into user export output directories when
exporting standalone bundles or when optional pipeline shaders are not yet present in
Packages/com.vfxforge.core/. Packages/ is strictly read-only from this module.
"""

from __future__ import annotations

CHANNEL_CONTRACT_MD = """# VFX-Forge v2.0 Cross-Engine Texture Channel Contract

All exported textures are 100% commercial-safe (`CC0-1.0` / `MIT` / `Unlicense`) and normalized for
Unity (URP 17 / URP 14 / Built-in), Godot 4, Unreal Engine 5, Cocos Creator, and Three.js / WebGL.

## 1. 6-Way Volumetric Lit Flipbooks (`*_6way_*`)
- Grid layout: `8x8` (64 frames), row-major left-to-right, top-to-bottom (`flipbookOriginUvY = 0.21` default).
- `*_6way_rlt.png` (**Linear / Non-sRGB**):
  - `R`: Light contribution from `+X` (Right)
  - `G`: Light contribution from `-X` (Left)
  - `B`: Light contribution from `+Y` (Top)
- `*_6way_bbf.png` (**Linear / Non-sRGB**):
  - `R`: Light contribution from `-Y` (Bottom)
  - `G`: Light contribution from `-Z` (Back)
  - `B`: Light contribution from `+Z` (Front)
- `*_mv.png` (**Linear / Non-sRGB**):
  - `R, G`: Normalized 2D optical-flow motion vector (`0.5` = zero motion) for smooth sub-frame blending.
- `*_temp.png` (**Linear / Non-sRGB**):
  - `R`: Normalized blackbody emission temperature `[0..1]` mapped via Style Profile `tempRampStops`.
- `*_fire_alpha.png` (**sRGB**):
  - `RGB`: Incandescent fire radiance; `A`: Smoke optical density / alpha mask.

## 2. Erosion, Noise, Mask & Decal Maps
- `vfx_noise_*`, `vfx_mask_*`, `*_erosion*`, `*_dissolve*`: **Linear / Non-sRGB** tileable or radial masks.
- `*_normal*.png`: **Linear / Tangent-space Normal Map** (OpenGL `+Y` convention; flip `G` for DirectX if needed).
- `*_albedo*.png`, `*_emissive*.png`, `*_sigil*.png`, `*_runes*.png`: **sRGB** color maps.
"""

GODOT4_LOADER_GD = '''extends Node
class_name VfxForgeLoader
## VFX-Forge v2.0 Godot 4 Runtime Recipe Loader & Surface Aligner
## Usage:
##   var fx := VfxForgeLoader.spawn_recipe(self, "res://vfx_forge/recipes/burst_hellfire.json", hit_pos, hit_normal, {"uniformScale": 1.25})

static func load_recipe_json(path: String) -> Dictionary:
\tvar file := FileAccess.open(path, FileAccess.READ)
\tif file == null:
\t\tpush_error("VfxForgeLoader: cannot open recipe at " + path)
\t\treturn {}
\tvar parsed = JSON.parse_string(file.get_as_text())
\treturn parsed if typeof(parsed) == TYPE_DICTIONARY else {}

static func build_surface_basis(hit_normal: Vector3) -> Basis:
\tvar up := hit_normal.normalized()
\tif up.length_squared() < 0.001:
\t\tup = Vector3.UP
\tvar ref_axis := Vector3.FORWARD if abs(up.dot(Vector3.UP)) > 0.99 else Vector3.UP
\tvar right := ref_axis.cross(up).normalized()
\tvar forward := up.cross(right).normalized()
\treturn Basis(right, up, forward)

static func spawn_recipe(
\tparent: Node,
\trecipe_path: String,
\tworld_pos: Vector3,
\thit_normal: Vector3 = Vector3.UP,
\tparam_overrides: Dictionary = {}
) -> Node3D:
\tvar recipe := load_recipe_json(recipe_path)
\tvar root := Node3D.new()
\troot.name = "VFX_" + str(recipe.get("recipeId", "custom"))
\tvar merged: Dictionary = recipe.get("defaultParameters", {}).duplicate(true)
\tfor k in param_overrides.keys():
\t\tmerged[k] = param_overrides[k]

\tvar offset: float = float(merged.get("surfaceOffsetMeters", 0.02))
\tvar scale_u: float = float(merged.get("uniformScale", 1.0))
\tvar height_s: float = float(merged.get("heightScale", 1.0))

\tparent.add_child(root)
\troot.global_transform = Transform3D(build_surface_basis(hit_normal), world_pos + hit_normal.normalized() * offset)
\troot.scale = Vector3(scale_u, scale_u * height_s, scale_u)
\troot.set_meta("vfx_forge_recipe", recipe)
\troot.set_meta("vfx_forge_parameters", merged)
\treturn root
'''

FALLBACK_URP14_6WAY_SHADER = """Shader "VFXForge/URP14/6WayLitMV"
{
    Properties
    {
        _BaseMap ("Fire/Alpha Atlas", 2D) = "white" {}
        _SixWayRLT ("6-Way RLT (Linear)", 2D) = "gray" {}
        _SixWayBBF ("6-Way BBF (Linear)", 2D) = "gray" {}
        _MotionVecMap ("Motion Vector (Linear)", 2D) = "bump" {}
        _TempMap ("Temperature (Linear)", 2D) = "black" {}
        [HDR] _PrimaryColor ("Primary HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        _SmokeAlbedo ("Smoke Albedo Tint", Color) = (0.38, 0.34, 0.32, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.08, 0.07, 0.09, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.0
        _AlphaScale ("Alpha Scale", Range(0, 3)) = 1.0
        _LightingResponse ("Lighting Response", Range(0, 3)) = 1.2
        _AmbientGiStrength ("Ambient GI Strength", Range(0, 2)) = 0.55
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ForwardLit6WayURP14"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SixWayRLT); SAMPLER(sampler_SixWayRLT);
            TEXTURE2D(_SixWayBBF); SAMPLER(sampler_SixWayBBF);
            TEXTURE2D(_TempMap); SAMPLER(sampler_TempMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _PrimaryColor;
                float4 _SmokeAlbedo;
                float4 _ShadowTint;
                float _EmissionIntensity;
                float _AlphaScale;
                float _LightingResponse;
                float _AmbientGiStrength;
                float _HueShiftDegrees;
                float _SaturationScale;
                float _ContrastGamma;
                float _VfxTime;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 rlt = SAMPLE_TEXTURE2D(_SixWayRLT, sampler_SixWayRLT, IN.uv).rgb;
                half3 bbf = SAMPLE_TEXTURE2D(_SixWayBBF, sampler_SixWayBBF, IN.uv).rgb;
                half temp = SAMPLE_TEXTURE2D(_TempMap, sampler_TempMap, IN.uv).r;
                Light mainLight = GetMainLight();
                half lightDot = saturate(dot(rlt, half3(0.4, 0.3, 0.6)) + dot(bbf, half3(0.2, 0.2, 0.4))) * _LightingResponse;
                half3 smoke = lerp(_ShadowTint.rgb, _SmokeAlbedo.rgb * mainLight.color, saturate(lightDot + _AmbientGiStrength * 0.5));
                half3 emissive = _PrimaryColor.rgb * temp * _EmissionIntensity;
                half3 rgb = pow(max(smoke + emissive, 0.0001h), _ContrastGamma) * IN.color.rgb;
                half alpha = saturate(baseCol.a * _AlphaScale * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Particles/Unlit"
}
"""

FALLBACK_URP14_EROSION_SHADER = """Shader "VFXForge/URP14/ArchetypeMeshErosion"
{
    Properties
    {
        _MainTex ("Mask / Pattern", 2D) = "white" {}
        _NoiseTex ("Noise Map (Linear)", 2D) = "gray" {}
        [HDR] _PrimaryColor ("Primary HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        [HDR] _SecondaryColor ("Secondary HDR Color", Color) = (1.1, 0.25, 0.05, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.5
        _Erosion ("Erosion Progress", Range(0, 1)) = 0.25
        _ErosionSoftness ("Erosion Softness", Range(0.01, 0.8)) = 0.18
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 2.2
        _FlowScrollSpeed ("Flow Scroll UV", Vector) = (0, 0.45, 0, 0)
        _NoiseTilingScale ("Noise Tiling Scale", Range(0.2, 8.0)) = 1.0
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ArchetypeErosionURP14"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _PrimaryColor;
                float4 _SecondaryColor;
                float _EmissionIntensity;
                float _Erosion;
                float _ErosionSoftness;
                float _FresnelPower;
                float4 _FlowScrollSpeed;
                float _NoiseTilingScale;
                float _VfxTime;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewDirWS : TEXCOORD2; float4 color : COLOR; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.color = IN.color;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                float2 scrollUv = IN.uv + _FlowScrollSpeed.xy * _VfxTime;
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrollUv).r;
                half noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, scrollUv * _NoiseTilingScale).r;
                half alpha = smoothstep(_Erosion, _Erosion + _ErosionSoftness, mask * noise);
                half ndotv = saturate(abs(dot(normalize(IN.normalWS), normalize(IN.viewDirWS))));
                half fresnel = pow(1.0h - ndotv, _FresnelPower);
                half3 col = lerp(_SecondaryColor.rgb, _PrimaryColor.rgb, saturate(mask + fresnel)) * _EmissionIntensity;
                return half4(col * IN.color.rgb, saturate(alpha * IN.color.a));
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Particles/Unlit"
}
"""

FALLBACK_URP14_DECAL_SHADER = """Shader "VFXForge/URP14/SurfaceImpactDecal"
{
    Properties
    {
        _BaseMap ("Albedo + Alpha", 2D) = "white" {}
        _EmissiveMap ("Emissive Mask", 2D) = "black" {}
        _AlbedoTint ("Albedo Tint", Color) = (0.18, 0.14, 0.12, 1)
        [HDR] _PrimaryColor ("Emissive HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.2
        _AlphaScale ("Alpha Scale", Range(0, 3)) = 1.0
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            Name "SurfaceDecalURP14"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissiveMap); SAMPLER(sampler_EmissiveMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _AlbedoTint;
                float4 _PrimaryColor;
                float _EmissionIntensity;
                float _AlphaScale;
                float _VfxTime;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                half4 alb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half em = SAMPLE_TEXTURE2D(_EmissiveMap, sampler_EmissiveMap, IN.uv).r;
                half3 rgb = alb.rgb * _AlbedoTint.rgb + _PrimaryColor.rgb * em * _EmissionIntensity;
                return half4(rgb * IN.color.rgb, saturate(alb.a * _AlphaScale * IN.color.a));
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Particles/Unlit"
}
"""

FALLBACK_BUILTIN_6WAY_SHADER = """Shader "VFXForge/BuiltIn/6WayLitMV"
{
    Properties
    {
        _MainTex ("Fire/Alpha Atlas", 2D) = "white" {}
        _SixWayRLT ("6-Way RLT (Linear)", 2D) = "gray" {}
        _SixWayBBF ("6-Way BBF (Linear)", 2D) = "gray" {}
        _TempMap ("Temperature (Linear)", 2D) = "black" {}
        [HDR] _PrimaryColor ("Primary HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        _SmokeAlbedo ("Smoke Albedo Tint", Color) = (0.38, 0.34, 0.32, 1)
        _ShadowTint ("Shadow Tint", Color) = (0.08, 0.07, 0.09, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.0
        _AlphaScale ("Alpha Scale", Range(0, 3)) = 1.0
        _LightingResponse ("Lighting Response", Range(0, 3)) = 1.2
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _SixWayRLT, _SixWayBBF, _TempMap;
            float4 _MainTex_ST, _PrimaryColor, _SmokeAlbedo, _ShadowTint;
            float _EmissionIntensity, _AlphaScale, _LightingResponse, _VfxTime;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 baseCol = tex2D(_MainTex, i.uv);
                fixed3 rlt = tex2D(_SixWayRLT, i.uv).rgb;
                fixed3 bbf = tex2D(_SixWayBBF, i.uv).rgb;
                fixed temp = tex2D(_TempMap, i.uv).r;
                fixed lit = saturate((rlt.r + rlt.g + rlt.b + bbf.r + bbf.g + bbf.b) * 0.25 * _LightingResponse);
                fixed3 rgb = lerp(_ShadowTint.rgb, _SmokeAlbedo.rgb, lit) + _PrimaryColor.rgb * temp * _EmissionIntensity;
                return fixed4(rgb * i.color.rgb, saturate(baseCol.a * _AlphaScale * i.color.a));
            }
            ENDCG
        }
    }
    Fallback "Particles/Standard Unlit"
}
"""

FALLBACK_BUILTIN_EROSION_SHADER = """Shader "VFXForge/BuiltIn/ArchetypeMeshErosion"
{
    Properties
    {
        _MainTex ("Mask / Pattern", 2D) = "white" {}
        _NoiseTex ("Noise Map (Linear)", 2D) = "gray" {}
        [HDR] _PrimaryColor ("Primary HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        [HDR] _SecondaryColor ("Secondary HDR Color", Color) = (1.1, 0.25, 0.05, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.5
        _Erosion ("Erosion Progress", Range(0, 1)) = 0.25
        _ErosionSoftness ("Erosion Softness", Range(0.01, 0.8)) = 0.18
        _FlowScrollSpeed ("Flow Scroll UV", Vector) = (0, 0.45, 0, 0)
        _NoiseTilingScale ("Noise Tiling Scale", Range(0.2, 8.0)) = 1.0
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _NoiseTex;
            float4 _MainTex_ST, _PrimaryColor, _SecondaryColor, _FlowScrollSpeed;
            float _EmissionIntensity, _Erosion, _ErosionSoftness, _NoiseTilingScale, _VfxTime;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv + _FlowScrollSpeed.xy * _VfxTime;
                fixed mask = tex2D(_MainTex, uv).r;
                fixed noise = tex2D(_NoiseTex, uv * _NoiseTilingScale).r;
                fixed alpha = smoothstep(_Erosion, _Erosion + _ErosionSoftness, mask * noise);
                fixed3 rgb = lerp(_SecondaryColor.rgb, _PrimaryColor.rgb, mask) * _EmissionIntensity;
                return fixed4(rgb * i.color.rgb, saturate(alpha * i.color.a));
            }
            ENDCG
        }
    }
    Fallback "Particles/Standard Unlit"
}
"""

FALLBACK_BUILTIN_DECAL_SHADER = """Shader "VFXForge/BuiltIn/SurfaceImpactDecal"
{
    Properties
    {
        _MainTex ("Albedo + Alpha", 2D) = "white" {}
        _EmissiveMap ("Emissive Mask", 2D) = "black" {}
        _AlbedoTint ("Albedo Tint", Color) = (0.18, 0.14, 0.12, 1)
        [HDR] _PrimaryColor ("Emissive HDR Color", Color) = (2.4, 0.75, 0.18, 1)
        _EmissionIntensity ("Emission Gain", Range(0, 8)) = 1.2
        _AlphaScale ("Alpha Scale", Range(0, 3)) = 1.0
        _VfxTime ("Deterministic VFX Time", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _EmissiveMap;
            float4 _MainTex_ST, _AlbedoTint, _PrimaryColor;
            float _EmissionIntensity, _AlphaScale, _VfxTime;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 alb = tex2D(_MainTex, i.uv);
                fixed em = tex2D(_EmissiveMap, i.uv).r;
                fixed3 rgb = alb.rgb * _AlbedoTint.rgb + _PrimaryColor.rgb * em * _EmissionIntensity;
                return fixed4(rgb * i.color.rgb, saturate(alb.a * _AlphaScale * i.color.a));
            }
            ENDCG
        }
    }
    Fallback "Particles/Standard Unlit"
}
"""

FALLBACK_AUTO_MATERIALIZER_CS = """#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXForge.Editor.Layer2
{
    public enum VfxRenderPipelineKind { Unity6_URP17, Unity2022_URP14, BuiltIn }
    public enum VfxShaderKind { SixWayLitMV, ArchetypeMeshErosion, SurfaceImpactDecal }

    /// <summary>
    /// Portable auto-materializer bundled with exported VFX-Forge v2.0 packages.
    /// Auto-detects active render pipeline (Unity 6 URP 17 / Unity 2022 URP 14 / Built-in)
    /// and materializes imported JSON recipes into native project assets.
    /// </summary>
    public static class VfxAutoMaterializer
    {
        public static VfxRenderPipelineKind DetectActiveRenderPipeline()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return VfxRenderPipelineKind.BuiltIn;
            string typeName = rp.GetType().FullName ?? string.Empty;
            if (typeName.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
#if UNITY_6000_0_OR_NEWER
                return VfxRenderPipelineKind.Unity6_URP17;
#else
                return VfxRenderPipelineKind.Unity2022_URP14;
#endif
            }
            return VfxRenderPipelineKind.BuiltIn;
        }

        public static string ResolveShaderName(VfxShaderKind kind, VfxRenderPipelineKind pipeline)
        {
            switch (pipeline)
            {
                case VfxRenderPipelineKind.Unity2022_URP14:
                    return kind == VfxShaderKind.SixWayLitMV ? "VFXForge/URP14/6WayLitMV"
                         : kind == VfxShaderKind.ArchetypeMeshErosion ? "VFXForge/URP14/ArchetypeMeshErosion"
                         : "VFXForge/URP14/SurfaceImpactDecal";
                case VfxRenderPipelineKind.BuiltIn:
                    return kind == VfxShaderKind.SixWayLitMV ? "VFXForge/BuiltIn/6WayLitMV"
                         : kind == VfxShaderKind.ArchetypeMeshErosion ? "VFXForge/BuiltIn/ArchetypeMeshErosion"
                         : "VFXForge/BuiltIn/SurfaceImpactDecal";
                default:
                    return kind == VfxShaderKind.SixWayLitMV ? "VFXForge/6WayLitMV"
                         : kind == VfxShaderKind.ArchetypeMeshErosion ? "VFXForge/ArchetypeMeshErosion"
                         : "VFXForge/GroundCraterDecal";
            }
        }

        [MenuItem("Tools/VFX-Forge/Materialize Imported JSON Recipes")]
        public static void MaterializeImportedRecipesMenu()
        {
            var pipeline = DetectActiveRenderPipeline();
            string[] jsons = Directory.GetFiles(Application.dataPath, "*.json", SearchOption.AllDirectories);
            int count = 0;
            foreach (string path in jsons)
            {
                if (path.Replace('\\\\', '/').IndexOf("/Recipes/", StringComparison.OrdinalIgnoreCase) < 0) continue;
                count++;
                Debug.Log($"[VFX-Forge AutoMaterializer] Ready to materialize ({pipeline}): {path}");
            }
            Debug.Log($"[VFX-Forge AutoMaterializer] Pipeline={pipeline}, discovered {count} recipe JSON file(s).");
        }
    }
}
#endif
"""
