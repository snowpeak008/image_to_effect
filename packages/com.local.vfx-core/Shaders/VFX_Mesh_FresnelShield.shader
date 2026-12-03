Shader "VFXCore/Mesh Fresnel Shield"
{
    Properties
    {
        [Header(Fresnel Rim and Core)]
        [HDR] _FresnelColor ("Fresnel Rim Color (HDR)", Color) = (0.25, 1.2, 2.2, 1.0)
        [HDR] _CoreColor ("Core Fill Color (HDR)", Color) = (0.04, 0.2, 0.4, 0.25)
        _FresnelPower ("Fresnel Power", Range(0.2, 12.0)) = 3.0
        _FresnelBias ("Fresnel Bias", Range(0.0, 1.0)) = 0.05
        [Toggle] _InvertFresnel ("Invert Fresnel (Energy Core Mode)", Float) = 0
        _EmissionIntensity ("Emission Intensity", Range(0.0, 20.0)) = 1.0

        [Header(Dual Layer Scrolling Energy)]
        _FlowTex ("Flow Energy Texture", 2D) = "white" {}
        _FlowScroll ("Layer 1 (XY) and Layer 2 (ZW) Scroll", Vector) = (0.0, 0.35, 0.15, -0.25)
        _FlowLayer2Tiling ("Layer 2 Tiling Multiplier (XY)", Vector) = (1.35, 1.35, 0, 0)
        _FlowIntensity ("Flow Intensity", Range(0.0, 5.0)) = 0.85
        [HDR] _FlowColor ("Flow Tint Color (HDR)", Color) = (0.4, 1.1, 1.8, 1.0)

        [Header(Dissolve and Burn Edge)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (0.0, 0.2, 0, 0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.001, 0.5)) = 0.08
        _EdgeWidth ("Dissolve Edge Width", Range(0.0, 0.4)) = 0.07
        [HDR] _EdgeColor ("Dissolve Edge Color (HDR)", Color) = (0.8, 2.2, 3.5, 1.0)

        [Header(Optional LUT Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT Remapping", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 1
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Vertex Normal Pulse Wave)]
        [Toggle(_USE_VERTEX_WAVE)] _UseVertexWave ("Enable Vertex Pulse Wave", Float) = 0
        _VertexWaveAmp ("Vertex Wave Amplitude", Range(0.0, 0.5)) = 0.025
        _VertexWaveFreq ("Vertex Wave Frequency", Range(0.1, 30.0)) = 4.0
        _VertexWaveSpeed ("Vertex Wave Speed", Range(-20.0, 20.0)) = 2.5

        [Header(Depth Intersection and Soft Fade)]
        [Toggle(_USE_DEPTH_INTERSECTION)] _UseDepthIntersection ("Enable Depth Intersection Highlight", Float) = 1
        _IntersectionDepth ("Intersection Depth Range", Range(0.0, 5.0)) = 0.6
        _IntersectionPower ("Intersection Falloff Power", Range(0.5, 8.0)) = 2.0
        [HDR] _IntersectionColor ("Intersection Highlight Color (HDR)", Color) = (0.6, 2.0, 3.2, 1.0)
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particle Fade", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.5

        [Header(Particle Custom Streams TEXCOORD1)]
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:FlowMult z:GlowAdd w:VOffset)", Float) = 0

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
            "PreviewType" = "Sphere"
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

            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _USE_VERTEX_WAVE
            #pragma shader_feature_local _USE_DEPTH_INTERSECTION
            #pragma shader_feature_local _SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #if defined(_USE_DEPTH_INTERSECTION) || defined(_SOFT_PARTICLES)
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "VFXCommon.hlsl"

            TEXTURE2D(_FlowTex);     SAMPLER(sampler_FlowTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FresnelColor;
                half4 _CoreColor;
                half _FresnelPower;
                half _FresnelBias;
                half _InvertFresnel;
                half _EmissionIntensity;

                float4 _FlowTex_ST;
                float4 _FlowScroll;
                float4 _FlowLayer2Tiling;
                half _FlowIntensity;
                half4 _FlowColor;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _DissolveSoftness;
                half _EdgeWidth;
                half4 _EdgeColor;

                half _LutRow;
                half _LutRowCount;
                half _LutPower;

                float _VertexWaveAmp;
                float _VertexWaveFreq;
                float _VertexWaveSpeed;

                float _IntersectionDepth;
                float _IntersectionPower;
                half4 _IntersectionColor;
                float _SoftParticleFade;

                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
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
                float4 uvFlowDiss : TEXCOORD0; // xy = flowUV, zw = dissolveUV
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                float2 eyeFog     : TEXCOORD3; // x = eyeDepth, y = fogFactor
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

                float3 posOS = input.positionOS.xyz;

                #ifdef _USE_VERTEX_WAVE
                float wavePhase = dot(posOS, float3(1.0, 1.37, 0.73)) * _VertexWaveFreq + _Time.y * _VertexWaveSpeed;
                posOS += SafeNormalize(input.normalOS) * (sin(wavePhase) * _VertexWaveAmp);
                #endif

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = half3(normInputs.normalWS);
                output.color = input.color;

                float2 flowUV = TRANSFORM_TEX(input.uv, _FlowTex);
                float2 dissolveUV = TRANSFORM_TEX(input.uv, _DissolveTex);

                #ifdef _USE_CUSTOM_STREAMS
                flowUV.y += input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                output.uvFlowDiss = float4(flowUV, dissolveUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half dissolveAdd = (half)0.0;
                half flowMult = (half)1.0;
                half emissionAdd = (half)0.0;

                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                flowMult = (half)input.custom1.y;
                emissionAdd = (half)input.custom1.z;
                #endif

                half3 normalWS = half3(SafeNormalize(float3(input.normalWS)));
                normalWS = IS_FRONT_VFACE(frontFace, normalWS, -normalWS);
                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));

                half fresnel = VFXComputeFresnel(normalWS, viewDirWS, _FresnelPower, _FresnelBias, _InvertFresnel);

                // Dual-layer scrolling energy interference pattern
                float2 flowUV1 = VFXScrollUV(input.uvFlowDiss.xy, _FlowScroll.xy);
                float2 flowUV2 = VFXScrollUV(input.uvFlowDiss.xy * _FlowLayer2Tiling.xy, _FlowScroll.zw);
                half4 flowSample1 = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUV1);
                half4 flowSample2 = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, flowUV2);

                half flowEnergy = saturate((flowSample1.r + flowSample2.r) * (half)0.5);
                half3 flowContribution = flowEnergy * _FlowColor.rgb * (_FlowIntensity * flowMult);

                half3 baseShieldRGB = lerp(_CoreColor.rgb, _FresnelColor.rgb, fresnel) + flowContribution;
                half baseShieldAlpha = lerp(_CoreColor.a, _FresnelColor.a, fresnel);
                baseShieldAlpha = saturate(baseShieldAlpha + flowEnergy * _FlowColor.a * (_FlowIntensity * flowMult) * (half)0.35);
                if (_InvertFresnel > (half)0.5)
                {
                    baseShieldAlpha *= fresnel;
                }

                #ifdef _USE_LUT
                half energyKey = saturate(lerp(flowEnergy, (half)1.0, fresnel * (half)0.7));
                energyKey = pow(max(energyKey, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), energyKey, _LutRow, _LutRowCount);
                baseShieldRGB = lutSample.rgb * (fresnel + flowEnergy * _FlowIntensity * flowMult + (half)0.25);
                #endif

                half emission = max((half)0.0, _EmissionIntensity + emissionAdd);
                half3 finalRGB = baseShieldRGB * input.color.rgb * emission;
                half finalAlpha = baseShieldAlpha * input.color.a;

                #if defined(_USE_DEPTH_INTERSECTION) || defined(_SOFT_PARTICLES)
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                #endif

                #ifdef _USE_DEPTH_INTERSECTION
                half intersection = VFXComputeDepthIntersection(
                    screenUV,
                    input.eyeFog.x,
                    _IntersectionDepth,
                    _IntersectionPower
                );
                finalRGB += _IntersectionColor.rgb * intersection * input.color.rgb;
                finalAlpha = saturate(finalAlpha + intersection * _IntersectionColor.a * input.color.a);
                #endif

                #ifdef _SOFT_PARTICLES
                half softFade = VFXComputeSoftParticleFade(screenUV, input.eyeFog.x, _SoftParticleFade);
                finalAlpha *= softFade;
                #endif

                #ifdef _USE_DISSOLVE
                float2 scrolledDissolveUV = VFXScrollUV(input.uvFlowDiss.zw, _DissolveScroll.xy);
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

                finalAlpha = saturate(finalAlpha);

                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, input.eyeFog.y, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
