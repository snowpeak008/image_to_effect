Shader "VFXCore/Uber Flow Dissolve"
{
    Properties
    {
        [Header(Main Texture and Color)]
        [HDR] _BaseColor ("Base Color (HDR)", Color) = (1, 1, 1, 1)
        _EmissionIntensity ("Emission Intensity", Range(0.0, 20.0)) = 1.0
        _MainTex ("Main Texture", 2D) = "white" {}
        _MainScroll ("Main UV Scroll (XY)", Vector) = (0, -0.5, 0, 0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Alpha", Float) = 0

        [Header(Noise Distortion)]
        [Toggle(_USE_DISTORTION)] _UseDistortion ("Enable Distortion", Float) = 1
        _DistortTex ("Distortion Noise Texture", 2D) = "gray" {}
        _DistortScroll ("Distortion UV Scroll (XY)", Vector) = (0.1, -0.6, 0, 0)
        _DistortStrength ("Distortion Strength", Range(0.0, 1.0)) = 0.08
        _DistortAffectDissolve ("Distortion On Dissolve UV", Range(0.0, 1.0)) = 0.35

        [Header(Dissolve and Burn Edge)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Dissolve", Float) = 1
        _DissolveTex ("Dissolve Mask Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (0, -0.3, 0, 0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.001, 0.5)) = 0.08
        _EdgeWidth ("Burn Edge Width", Range(0.0, 0.4)) = 0.08
        [HDR] _EdgeColor ("Burn Edge Color (HDR)", Color) = (3.0, 1.1, 0.2, 1.0)

        [Header(LUT Color Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT Remapping", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 0
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Particle Custom Streams TEXCOORD1)]
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:DistortMult z:GlowAdd w:VOffset)", Float) = 0

        [Header(Soft Particles)]
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 1
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.5

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha, 1=Additive)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _USE_DISTORTION
            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _USE_CUSTOM_STREAMS
            #pragma shader_feature_local _SOFT_PARTICLES

            #ifdef _SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "VFXCommon.hlsl"

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_DistortTex);  SAMPLER(sampler_DistortTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _EmissionIntensity;
                float4 _MainTex_ST;
                float4 _MainScroll;
                half _UseMainRAsAlpha;

                float4 _DistortTex_ST;
                float4 _DistortScroll;
                float _DistortStrength;
                float _DistortAffectDissolve;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _DissolveSoftness;
                half _EdgeWidth;
                half4 _EdgeColor;

                half _LutRow;
                half _LutRowCount;
                half _LutPower;

                float _SoftParticleFade;
                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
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
                float4 uvMainDist : TEXCOORD0; // xy = mainUV, zw = distortUV
                float4 uvDissEye  : TEXCOORD1; // xy = dissolveUV, z = eyeDepth, w = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD2;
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
                output.color = input.color;

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex);
                float2 distortUV = TRANSFORM_TEX(input.uv, _DistortTex);
                float2 dissolveUV = TRANSFORM_TEX(input.uv, _DissolveTex);

                #ifdef _USE_CUSTOM_STREAMS
                mainUV.y += input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                output.uvMainDist = float4(mainUV, distortUV);
                output.uvDissEye = float4(
                    dissolveUV,
                    -posInputs.positionVS.z,
                    ComputeFogFactor(posInputs.positionCS.z)
                );

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half dissolveAdd = (half)0.0;
                float distortMult = 1.0;
                half emissionAdd = (half)0.0;

                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                distortMult = input.custom1.y;
                emissionAdd = (half)input.custom1.z;
                #endif

                float2 distortOffset = float2(0.0, 0.0);
                #ifdef _USE_DISTORTION
                float2 scrolledDistortUV = VFXScrollUV(input.uvMainDist.zw, _DistortScroll.xy);
                half2 distortSample = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, scrolledDistortUV).rg;
                distortOffset = VFXComputeDistortOffset(distortSample, _DistortStrength * distortMult);
                #endif

                float2 scrolledMainUV = VFXScrollUV(input.uvMainDist.xy, _MainScroll.xy) + distortOffset;
                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV);

                half baseAlpha = lerp(mainSample.a, mainSample.r, saturate(_UseMainRAsAlpha));
                half3 baseRGB = mainSample.rgb;

                #ifdef _USE_LUT
                half luma = dot(mainSample.rgb, half3(0.299, 0.587, 0.114));
                half lutKey = pow(max(luma, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                baseRGB = lutSample.rgb;
                #endif

                half emission = max((half)0.0, _EmissionIntensity + emissionAdd);
                half3 finalRGB = baseRGB * _BaseColor.rgb * input.color.rgb * emission;
                half finalAlpha = baseAlpha * _BaseColor.a * input.color.a;

                #ifdef _USE_DISSOLVE
                float2 scrolledDissolveUV = VFXScrollUV(input.uvDissEye.xy, _DissolveScroll.xy)
                                          + distortOffset * _DistortAffectDissolve;
                half dissolveNoise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, scrolledDissolveUV).r;
                half dissolveAmount = saturate(_DissolveAmount + dissolveAdd);
                half edgeMask = (half)0.0;
                half dissolveAlpha = VFXComputeDissolve(
                    dissolveNoise,
                    dissolveAmount,
                    _DissolveSoftness,
                    _EdgeWidth,
                    edgeMask
                );
                finalRGB += _EdgeColor.rgb * edgeMask * input.color.rgb;
                finalAlpha *= dissolveAlpha;
                #endif

                #ifdef _SOFT_PARTICLES
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(screenUV, input.uvDissEye.z, _SoftParticleFade);
                finalAlpha *= softFade;
                #endif

                finalAlpha = saturate(finalAlpha);

                // Additive blend detection (_DstBlend == BlendMode.One == 1)
                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, input.uvDissEye.w, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
