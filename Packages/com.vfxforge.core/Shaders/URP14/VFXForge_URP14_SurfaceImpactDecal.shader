Shader "VFXForge/URP14/SurfaceImpactDecal"
{
    Properties
    {
        _BaseMap ("Crater Albedo + Organic Alpha", 2D) = "white" {}
        _EmissiveMap ("Crater Magma / Frost Emissive", 2D) = "black" {}
        _NormalMap ("Crater Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1.0

        _AlbedoTint ("Charred Ground Tint", Color) = (0.35, 0.30, 0.28, 1)
        [HDR] _PrimaryColor ("Hot Fissure HDR Color", Color) = (2.8, 0.85, 0.18, 1)
        [HDR] _SecondaryColor ("Cooled Ember HDR Color", Color) = (0.95, 0.14, 0.04, 1)
        _HeatDecay ("Heat Cooling (1=Incandescent, 0=Cooled)", Range(0, 1.5)) = 1.0
        _EmissionIntensity ("Emissive Intensity", Range(0, 8)) = 2.2
        _Opacity ("Global Opacity", Range(0, 2)) = 1.0
        _RadialFade ("Outer Edge Feather", Range(0.5, 1.0)) = 0.92
        _ErosionSoftness ("Fissure Edge Softness", Range(0.01, 0.8)) = 0.18
        _AmbientStrength ("Ambient GI Strength", Range(0, 2)) = 0.55
        _FresnelPower ("Glancing Edge Fresnel Power", Range(0.5, 8.0)) = 2.2
        _NoiseTilingScale ("Emissive Detail Tiling Scale", Range(0.2, 8.0)) = 1.0
        _FlowScrollSpeed ("Magma Pulse Flow Speed (XY)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _UseManualTime ("Use Manual Deterministic Time", Range(0, 1)) = 1.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (2=Back Exterior Only)", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]
        Offset -3, -3

        Pass
        {
            Name "VFXForgeURP14SurfaceDecalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissiveMap); SAMPLER(sampler_EmissiveMap);
            TEXTURE2D(_NormalMap);   SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float _NormalStrength;
                float4 _AlbedoTint;
                float4 _PrimaryColor;
                float4 _SecondaryColor;
                float _HeatDecay;
                float _EmissionIntensity;
                float _Opacity;
                float _RadialFade;
                float _ErosionSoftness;
                float _AmbientStrength;
                float _FresnelPower;
                float _NoiseTilingScale;
                float4 _FlowScrollSpeed;
                float _UseManualTime;
                float _VfxTime;
                float _HueShiftDegrees;
                float _SaturationScale;
                float _ContrastGamma;
            CBUFFER_END

            float3 ApplyVfxColorGrading(float3 col, float hueDeg, float satScale, float contrastGamma)
            {
                float3 safeCol = max(col, 0.0);
                if (abs(hueDeg) > 0.01)
                {
                    float rad = hueDeg * (3.14159265 / 180.0);
                    float cosA = cos(rad);
                    float sinA = sin(rad);
                    float3 k = float3(0.57735027, 0.57735027, 0.57735027);
                    safeCol = safeCol * cosA + cross(k, safeCol) * sinA + k * dot(k, safeCol) * (1.0 - cosA);
                    safeCol = max(safeCol, 0.0);
                }
                float luma = dot(safeCol, float3(0.2126, 0.7152, 0.0722));
                safeCol = max(lerp(luma.xxx, safeCol, max(0.0, satScale)), 0.0);
                if (abs(contrastGamma - 1.0) > 0.001)
                {
                    safeCol = pow(max(safeCol, 1e-5), max(0.3, contrastGamma));
                }
                return safeCol;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.tangentWS = normInputs.tangentWS;
                output.bitangentWS = normInputs.bitangentWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float detTime = _VfxTime * step(0.5, _UseManualTime);
                float4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float2 emissiveUV = (input.uv - 0.5) * _NoiseTilingScale + 0.5 + _FlowScrollSpeed.xy * detTime;
                float3 emissiveSample = SAMPLE_TEXTURE2D(_EmissiveMap, sampler_EmissiveMap, emissiveUV).rgb;
                float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalStrength);

                float3x3 tbn = float3x3(normalize(input.tangentWS), normalize(input.bitangentWS), normalize(input.normalWS));
                float3 nWS = normalize(mul(normalTS, tbn));

                Light mainLight = GetMainLight();
                float ndl = saturate(dot(nWS, mainLight.direction) * 0.65 + 0.35);
                float3 litAlbedo = albedoSample.rgb * _AlbedoTint.rgb * (mainLight.color * ndl + SampleSH(nWS) * _AmbientStrength + 0.06);

                float3 vWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float glancingRim = pow(1.0 - saturate(dot(nWS, vWS)), max(0.5, _FresnelPower)) * 0.20;

                float fissureRaw = dot(emissiveSample, float3(0.35, 0.50, 0.15)) * 1.4;
                float fissureMask = smoothstep(0.05, 0.05 + max(0.01, _ErosionSoftness), fissureRaw);
                float heatFactor = saturate(_HeatDecay);
                float3 fissureColor = lerp(_SecondaryColor.rgb * 0.45, _PrimaryColor.rgb, saturate(fissureMask * heatFactor * 1.25));
                float3 emission = fissureColor * (fissureMask * _EmissionIntensity * (0.18 + 0.82 * heatFactor)) + _SecondaryColor.rgb * (glancingRim * fissureMask * heatFactor);

                float radialDist = length(input.uv * 2.0 - 1.0);
                float radialGuard = 1.0 - smoothstep(_RadialFade, 0.99, radialDist);

                float3 graded = ApplyVfxColorGrading(litAlbedo + emission, _HueShiftDegrees, _SaturationScale, _ContrastGamma);
                float3 finalColor = MixFog(graded, input.fogFactor);
                float finalAlpha = saturate(albedoSample.a * radialGuard * _Opacity);
                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Particles/Unlit"
}
