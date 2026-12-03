Shader "VFXCore/Ribbon Trail"
{
    Properties
    {
        [Header(Main Flow and Orientation)]
        [HDR] _BaseColor ("Base Color (HDR)", Color) = (1, 1, 1, 1)
        _EmissionIntensity ("Emission Intensity", Range(0.0, 20.0)) = 1.5
        _MainTex ("Ribbon Flow Texture", 2D) = "white" {}
        _MainScroll ("Flow UV Scroll (XY)", Vector) = (-2.0, 0.0, 0, 0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Alpha", Float) = 0
        [Toggle] _SwapUVAxis ("Swap U/V Axis (Use V Along Trail)", Float) = 0
        [Toggle] _FlipTrailDir ("Flip Head/Tail Direction", Float) = 0

        [Header(Secondary Noise Distortion)]
        [Toggle(_USE_DISTORTION)] _UseDistortion ("Enable Secondary Distortion", Float) = 1
        _DistortTex ("Distortion Noise Texture", 2D) = "gray" {}
        _DistortScroll ("Distortion UV Scroll (XY)", Vector) = (-1.4, 0.35, 0, 0)
        _DistortStrength ("Distortion Strength", Range(0.0, 1.0)) = 0.06

        [Header(Head Tail and Side Feathering)]
        _HeadFade ("Head Fade Length", Range(0.0, 0.5)) = 0.08
        _TailFade ("Tail Fade Length", Range(0.0, 0.95)) = 0.35
        _EdgeFade ("Side Edge Feather", Range(0.0, 0.5)) = 0.25

        [Header(Progressive Tail Dissolve)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Progressive Tail Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (-1.2, 0.0, 0, 0)
        _DissolveAmount ("Base Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _TailDissolveStrength ("Tail Gradient Erosion Strength", Range(0.0, 1.5)) = 0.65
        _TailDissolvePower ("Tail Gradient Curve Power", Range(0.25, 6.0)) = 1.6
        _DissolveSoftness ("Dissolve Softness", Range(0.001, 0.5)) = 0.1
        _EdgeWidth ("Burn Edge Width", Range(0.0, 0.4)) = 0.08
        [HDR] _EdgeColor ("Burn Edge Color (HDR)", Color) = (3.0, 1.0, 0.2, 1.0)

        [Header(Optional LUT Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT Remapping", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 0
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Soft Particles and Custom Streams)]
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.4
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:DistortMult z:GlowAdd w:FlowOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (1=Additive, 10=Alpha)", Float) = 1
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
            #pragma shader_feature_local _SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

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
                half _SwapUVAxis;
                half _FlipTrailDir;

                float4 _DistortTex_ST;
                float4 _DistortScroll;
                float _DistortStrength;

                half _HeadFade;
                half _TailFade;
                half _EdgeFade;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _TailDissolveStrength;
                half _TailDissolvePower;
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
                float4 uvRawMain  : TEXCOORD0; // xy = oriented raw UV (x=trail, y=width), zw = mainUV
                float4 uvDistDiss : TEXCOORD1; // xy = distortUV, zw = dissolveUV
                float2 eyeFog     : TEXCOORD2; // x = eyeDepth, y = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD3;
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

                // Canonical trail coordinates: x = along trail (0=tail, 1=head), y = across width (0..1)
                float2 orientedUV = (_SwapUVAxis > (half)0.5) ? input.uv.yx : input.uv.xy;
                orientedUV.x = (_FlipTrailDir > (half)0.5) ? (1.0 - orientedUV.x) : orientedUV.x;

                float2 mainUV = TRANSFORM_TEX(orientedUV, _MainTex);
                float2 distortUV = TRANSFORM_TEX(orientedUV, _DistortTex);
                float2 dissolveUV = TRANSFORM_TEX(orientedUV, _DissolveTex);

                #ifdef _USE_CUSTOM_STREAMS
                mainUV.x += input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                output.uvRawMain = float4(orientedUV, mainUV);
                output.uvDistDiss = float4(distortUV, dissolveUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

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

                float2 orientedUV = saturate(input.uvRawMain.xy);

                float2 distortOffset = float2(0.0, 0.0);
                #ifdef _USE_DISTORTION
                float2 scrolledDistortUV = VFXScrollUV(input.uvDistDiss.xy, _DistortScroll.xy);
                half2 distortSample = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, scrolledDistortUV).rg;
                distortOffset = VFXComputeDistortOffset(distortSample, _DistortStrength * distortMult);
                #endif

                float2 scrolledMainUV = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy) + distortOffset;
                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV);

                half baseAlpha = lerp(mainSample.a, mainSample.r, saturate(_UseMainRAsAlpha));
                half3 baseRGB = mainSample.rgb;

                #ifdef _USE_LUT
                half luma = dot(mainSample.rgb, half3(0.299, 0.587, 0.114));
                half lutKey = pow(max(luma, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                baseRGB = lutSample.rgb;
                #endif

                half ribbonMask = VFXComputeRibbonMask(orientedUV, _HeadFade, _TailFade, _EdgeFade);

                half emission = max((half)0.0, _EmissionIntensity + emissionAdd);
                half3 finalRGB = baseRGB * _BaseColor.rgb * input.color.rgb * emission;
                half finalAlpha = baseAlpha * ribbonMask * _BaseColor.a * input.color.a;

                #ifdef _USE_DISSOLVE
                float2 scrolledDissolveUV = VFXScrollUV(input.uvDistDiss.zw, _DissolveScroll.xy) + distortOffset * 0.5;
                half dissolveNoise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, scrolledDissolveUV).r;

                // Tail factor: 0 at head (x=1), 1 at tail (x=0)
                half rawTail = saturate((half)(1.0 - orientedUV.x));
                half tailGrad = (rawTail > (half)1e-5) ? pow(rawTail, _TailDissolvePower) : (half)0.0;
                half dissolveThreshold = saturate(_DissolveAmount + tailGrad * _TailDissolveStrength + dissolveAdd);

                half edgeMask = (half)0.0;
                half dissolveAlpha = VFXComputeDissolve(
                    dissolveNoise,
                    dissolveThreshold,
                    _DissolveSoftness,
                    _EdgeWidth,
                    edgeMask
                );
                finalRGB += _EdgeColor.rgb * edgeMask * ribbonMask * input.color.rgb;
                finalAlpha *= dissolveAlpha;
                #endif

                #ifdef _SOFT_PARTICLES
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(screenUV, input.eyeFog.x, _SoftParticleFade);
                finalAlpha *= softFade;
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
