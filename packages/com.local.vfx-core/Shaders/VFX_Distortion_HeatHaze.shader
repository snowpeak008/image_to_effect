Shader "VFXCore/Distortion Heat Haze"
{
    Properties
    {
        [Header(Refraction Noise or Normal Map)]
        _DistortTex ("Distortion Noise / Normal Map", 2D) = "bump" {}
        [Toggle(_DISTORT_NORMAL_MAP)] _IsNormalMap ("Treat Distortion Texture As Normal Map", Float) = 0
        _DistortScroll ("Layer 1 (XY) and Layer 2 (ZW) Scroll", Vector) = (0.0, 0.35, 0.08, 0.22)
        _DistortStrength ("Screen Refraction Strength", Range(0.0, 0.25)) = 0.035

        [Header(Radial and Texture Masking)]
        _MaskTex ("Alpha Mask Texture", 2D) = "white" {}
        [Toggle] _UseMaskRAsAlpha ("Use Mask Red Channel As Alpha", Float) = 1
        [Toggle(_USE_RADIAL_MASK)] _UseRadialMask ("Enable Built-in Radial Soft Mask", Float) = 1
        _RadialSoftness ("Radial Mask Softness", Range(0.05, 1.0)) = 0.5
        _MaskPower ("Mask Falloff Power", Range(0.25, 4.0)) = 1.2

        [Header(Hollow Ring Shockwave Mode)]
        [Toggle] _RingMaskEnable ("Enable Hollow Shockwave Ring", Float) = 0
        _RingInnerRadius ("Shockwave Ring Inner Radius", Range(0.0, 0.95)) = 0.58
        _RingOuterRadius ("Shockwave Ring Outer Radius", Range(0.1, 1.0)) = 0.96
        _RingSoftness ("Shockwave Ring Softness", Range(0.02, 0.4)) = 0.14

        [Header(Depth Safety and Soft Fade)]
        [Toggle(_DEPTH_AWARE_DISTORTION)] _DepthAwareDistortion ("Prevent Foreground Bleeding (Depth Aware)", Float) = 1
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.3

        [Header(Subtle Atmosphere Tint and Chromatic)]
        [HDR] _TintColor ("Refraction Tint Color", Color) = (1, 1, 1, 1)
        _TintAmount ("Tint Blend Amount", Range(0.0, 1.0)) = 0.0
        _ChromaticAberration ("Chromatic Aberration", Range(0.0, 0.02)) = 0.0

        [Header(Particle Custom Streams TEXCOORD1)]
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:FadeMult y:StrengthMult w:VOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull [_Cull]
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #pragma shader_feature_local _DISTORT_NORMAL_MAP
            #pragma shader_feature_local _USE_RADIAL_MASK
            #pragma shader_feature_local _DEPTH_AWARE_DISTORTION
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #define VFX_USE_DEPTH_TEXTURE

            #include "VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_DistortTex); SAMPLER(sampler_DistortTex);
            TEXTURE2D(_MaskTex);    SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DistortTex_ST;
                float4 _DistortScroll;
                float _DistortStrength;

                float4 _MaskTex_ST;
                half _UseMaskRAsAlpha;
                half _RadialSoftness;
                half _MaskPower;

                half _RingMaskEnable;
                half _RingInnerRadius;
                half _RingOuterRadius;
                half _RingSoftness;

                float _SoftParticleFade;

                half4 _TintColor;
                half _TintAmount;
                float _ChromaticAberration;

                float _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD1;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float4 uvDistMask : TEXCOORD0; // xy = distortUV, zw = maskUV
                float4 uvRawEye   : TEXCOORD1; // xy = raw UV [0..1], z = eyeDepth, w = fresnelEdgeFade
                float3 positionWS : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.color = input.color;

                float2 distortUV = TRANSFORM_TEX(input.uv, _DistortTex);
                float2 maskUV = TRANSFORM_TEX(input.uv, _MaskTex);

                #ifdef _USE_CUSTOM_STREAMS
                distortUV.y += input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                float normLenSq = dot(input.normalOS, input.normalOS);
                float fresnelEdgeFade = 1.0;
                float3 normalWS = float3(0.0, 0.0, 0.0);
                if (normLenSq > 1e-4)
                {
                    normalWS = SafeNormalize(TransformObjectToWorldNormal(input.normalOS));
                    float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                    float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
                    fresnelEdgeFade = smoothstep(0.08, 0.55, ndotv);
                }

                output.normalWS = normalWS;
                output.uvDistMask = float4(distortUV, maskUV);
                output.uvRawEye = float4(input.uv, -posInputs.positionVS.z, fresnelEdgeFade);

                return output;
            }

            float2 SampleRefractionVector(float2 uv)
            {
                half4 texSample = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, uv);
                #ifdef _DISTORT_NORMAL_MAP
                half3 unpacked = UnpackNormal(texSample);
                return float2(unpacked.xy);
                #else
                return float2(texSample.rg) * 2.0 - 1.0;
                #endif
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half customFade = (half)1.0;
                float customStrengthMult = 1.0;

                #ifdef _USE_CUSTOM_STREAMS
                customFade = saturate((half)input.custom1.x);
                customStrengthMult = input.custom1.y;
                #endif

                // Masking: texture mask * optional radial mask * vertex alpha * Custom1.x
                half4 maskSample = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uvDistMask.zw);
                half maskAlpha = lerp(maskSample.a, maskSample.r, saturate(_UseMaskRAsAlpha));

                #ifdef _USE_RADIAL_MASK
                float2 centeredUV = input.uvRawEye.xy * 2.0 - 1.0;
                half radialDist = (half)length(centeredUV);
                half radialMask = (half)1.0 - smoothstep((half)1.0 - _RadialSoftness, (half)1.0, radialDist);
                maskAlpha *= radialMask;
                #endif

                maskAlpha = (maskAlpha > (half)1e-5) ? pow(max(maskAlpha, (half)1e-5), _MaskPower) : (half)0.0;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(screenUV, input.uvRawEye.z, _SoftParticleFade);

                half viewEdgeWeight = (half)input.uvRawEye.w;
                if (_RingMaskEnable > (half)0.5)
                {
                    float radial;
                    float normSq = dot(input.normalWS, input.normalWS);
                    if (normSq > 1e-4)
                    {
                        float3 normalWS = SafeNormalize(input.normalWS);
                        float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                        radial = saturate(1.0 - abs(dot(normalWS, viewDirWS)));
                    }
                    else
                    {
                        radial = saturate(length(input.uvRawEye.xy * 2.0 - 1.0));
                    }

                    float ringSoft = max((float)_RingSoftness, 0.005);
                    float ringMask = smoothstep((float)_RingInnerRadius, (float)_RingInnerRadius + ringSoft, radial)
                                   * (1.0 - smoothstep((float)_RingOuterRadius - ringSoft, (float)_RingOuterRadius, radial));
                    viewEdgeWeight = (half)saturate(ringMask);
                }

                half finalWeight = saturate(maskAlpha * input.color.a * customFade * softFade * viewEdgeWeight);

                // Dual-layer scrolling distortion (Layer 2 activates when zw scroll is non-zero)
                float2 uv1 = VFXScrollUV(input.uvDistMask.xy, _DistortScroll.xy);
                float2 offsetVec = SampleRefractionVector(uv1);

                float hasLayer2 = step(1e-5, dot(_DistortScroll.zw, _DistortScroll.zw));
                if (hasLayer2 > 0.5)
                {
                    float2 uv2 = VFXScrollUV(input.uvDistMask.xy * 1.37, _DistortScroll.zw);
                    offsetVec = (offsetVec + SampleRefractionVector(uv2)) * 0.5;
                }

                // Fade distortion smoothly near screen borders to prevent UV clamping streaks
                float2 edgeDist = min(screenUV, 1.0 - screenUV);
                float borderGuard = saturate(min(edgeDist.x, edgeDist.y) * 16.0);

                float2 uvOffset = offsetVec * (_DistortStrength * customStrengthMult * finalWeight * borderGuard);
                float2 refractedUV = clamp(screenUV + uvOffset, float2(0.001, 0.001), float2(0.999, 0.999));

                #ifdef _DEPTH_AWARE_DISTORTION
                float refractedDepth = VFXSampleSceneEyeDepth(refractedUV);
                // Smooth depth fade prevents foreground bleeding without hard binary step aliasing along depth edges
                float depthValid = smoothstep(input.uvRawEye.z - 0.35, input.uvRawEye.z + 0.45, refractedDepth);
                refractedUV = lerp(screenUV, refractedUV, depthValid);
                uvOffset *= depthValid;
                #endif

                half3 sceneColor;
                if (_ChromaticAberration > 1e-5)
                {
                    float2 caShift = offsetVec * (_ChromaticAberration * customStrengthMult * finalWeight * borderGuard);
                    #ifdef _DEPTH_AWARE_DISTORTION
                    caShift *= depthValid;
                    #endif
                    float2 uvR = clamp(refractedUV + caShift, float2(0.001, 0.001), float2(0.999, 0.999));
                    float2 uvB = clamp(refractedUV - caShift, float2(0.001, 0.001), float2(0.999, 0.999));
                    sceneColor.r = (half)SampleSceneColor(uvR).r;
                    sceneColor.g = (half)SampleSceneColor(refractedUV).g;
                    sceneColor.b = (half)SampleSceneColor(uvB).b;
                }
                else
                {
                    sceneColor = half3(SampleSceneColor(refractedUV));
                }

                half3 tinted = sceneColor * lerp(half3(1.0, 1.0, 1.0), _TintColor.rgb * input.color.rgb, saturate(_TintAmount));

                return half4(tinted, finalWeight);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
