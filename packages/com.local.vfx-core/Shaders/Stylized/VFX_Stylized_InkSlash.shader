Shader "VFXCore/Stylized Ink Slash"
{
    Properties
    {
        [Header(Primary Ink Layer)]
        _InkColor ("Primary Ink Color (Deep Sumi)", Color) = (0.031, 0.039, 0.055, 1.0)
        _MainTex ("Brush Stroke Texture", 2D) = "white" {}
        _MainScroll ("Brush Flow Scroll (XY)", Vector) = (-1.8, 0.0, 0.0, 0.0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Density", Float) = 1
        [Toggle] _SwapUVAxis ("Swap U/V Axis (Use V Along Slash)", Float) = 0
        [Toggle] _FlipTrailDir ("Flip Head/Tail Direction", Float) = 0

        [Header(Dark Room Rim Visibility)]
        [HDR] _InkRimGlowColor ("Dark Room Rim Glow Color (HDR)", Color) = (0.95, 0.92, 0.85, 1.0)
        _InkRimGlowIntensity ("Rim Glow Intensity", Range(0.0, 4.0)) = 0.45
        _InkRimWidth ("Rim Silhouette Width", Range(0.01, 0.45)) = 0.14

        [Header(Accent Layer Cinnabar or Gold)]
        [HDR] _AccentColor ("Accent Color (HDR Cinnabar Gold)", Color) = (3.4, 0.28, 0.12, 1.0)
        _AccentIntensity ("Accent Intensity", Range(0.0, 8.0)) = 1.25
        _AccentSpinePos ("Blade Ridge Position V", Range(0.0, 1.0)) = 0.68
        _AccentSpineWidth ("Blade Ridge Width", Range(0.01, 0.5)) = 0.16
        _AccentEdgeWeight ("Flying White Edge Accent Weight", Range(0.0, 2.0)) = 0.85
        _AccentThreshold ("Accent Cutoff Threshold", Range(0.0, 0.95)) = 0.38

        [Header(Flying White Bristle Tear)]
        _StreakTex ("Flying White Streak Noise", 2D) = "white" {}
        _StreakScroll ("Streak Flow Scroll (XY)", Vector) = (-2.6, 0.0, 0.0, 0.0)
        _StreakStrength ("Flying White Bristle Strength", Range(0.0, 1.5)) = 0.65
        _TailDryBrush ("Tail Dry Brush Erosion", Range(0.0, 1.2)) = 0.55

        [Header(Calligraphic Taper and Contrast)]
        _HeadFade ("Brush Tip Head Fade", Range(0.0, 0.45)) = 0.06
        _TailFade ("Brush Tail Fade", Range(0.0, 0.9)) = 0.32
        _EdgeCutoff ("Side Edge Taper Cutoff", Range(0.0, 0.5)) = 0.18
        _CutoffThreshold ("Ink Hard Edge Cutoff", Range(0.0, 0.95)) = 0.30
        _InkSharpness ("Ink Edge Sharpness", Range(0.002, 0.35)) = 0.035

        [Header(Wet Ink Spread Distortion)]
        [Toggle(_USE_DISTORTION)] _UseDistortion ("Enable Ink Spread Distortion", Float) = 1
        _DistortTex ("Distortion Noise Texture", 2D) = "gray" {}
        _DistortScroll ("Distortion UV Scroll (XY)", Vector) = (-1.1, 0.25, 0.0, 0.0)
        _DistortStrength ("Distortion Strength", Range(0.0, 0.5)) = 0.045

        [Header(Progressive Ink Dissolve)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Ink Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (-1.2, 0.0, 0.0, 0.0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.002, 0.35)) = 0.04
        _EdgeWidth ("Accent Dissolve Edge Width", Range(0.0, 0.35)) = 0.08

        [Header(Optional LUT Accent Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT For Accent Layer", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 0
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Soft Particles and Custom1)]
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.4
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:StreakMult z:AccentAdd w:FlowOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha Recommended)", Float) = 10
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

            #include "../VFXCommon.hlsl"

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_StreakTex);   SAMPLER(sampler_StreakTex);
            TEXTURE2D(_DistortTex);  SAMPLER(sampler_DistortTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _InkColor;
                float4 _MainTex_ST;
                float4 _MainScroll;
                half _UseMainRAsAlpha;
                half _SwapUVAxis;
                half _FlipTrailDir;

                half4 _InkRimGlowColor;
                half _InkRimGlowIntensity;
                half _InkRimWidth;

                half4 _AccentColor;
                half _AccentIntensity;
                half _AccentSpinePos;
                half _AccentSpineWidth;
                half _AccentEdgeWeight;
                half _AccentThreshold;

                float4 _StreakTex_ST;
                float4 _StreakScroll;
                half _StreakStrength;
                half _TailDryBrush;

                half _HeadFade;
                half _TailFade;
                half _EdgeCutoff;
                half _CutoffThreshold;
                half _InkSharpness;

                float4 _DistortTex_ST;
                float4 _DistortScroll;
                float _DistortStrength;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _DissolveSoftness;
                half _EdgeWidth;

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
                float4 positionCS   : SV_POSITION;
                half4 color         : COLOR;
                float4 uvRawMain    : TEXCOORD0; // xy = oriented UV (x=along slash, y=across width), zw = mainUV
                float4 uvStreakDist : TEXCOORD1; // xy = streakUV, zw = distortUV
                float4 uvDissEyeFog : TEXCOORD2; // xy = dissolveUV, z = eyeDepth, w = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1      : TEXCOORD3;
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

                // Canonical slash coordinates: x = along slash (0=tail, 1=tip), y = across width (0..1)
                float2 orientedUV = (_SwapUVAxis > (half)0.5) ? input.uv.yx : input.uv.xy;
                orientedUV.x = (_FlipTrailDir > (half)0.5) ? (1.0 - orientedUV.x) : orientedUV.x;

                float2 mainUV = TRANSFORM_TEX(orientedUV, _MainTex);
                float2 streakUV = TRANSFORM_TEX(orientedUV, _StreakTex);
                float2 distortUV = TRANSFORM_TEX(orientedUV, _DistortTex);
                float2 dissolveUV = TRANSFORM_TEX(orientedUV, _DissolveTex);

                #ifdef _USE_CUSTOM_STREAMS
                mainUV.x += input.custom1.w;
                streakUV.x += input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                output.uvRawMain = float4(orientedUV, mainUV);
                output.uvStreakDist = float4(streakUV, distortUV);
                output.uvDissEyeFog = float4(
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
                half streakMult = (half)1.0;
                half accentAdd = (half)0.0;

                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                streakMult = max((half)0.0, (half)input.custom1.y);
                accentAdd = (half)input.custom1.z;
                #endif

                float2 orientedUV = saturate(input.uvRawMain.xy);

                float2 distortOffset = float2(0.0, 0.0);
                #ifdef _USE_DISTORTION
                float2 scrolledDistortUV = VFXScrollUV(input.uvStreakDist.zw, _DistortScroll.xy);
                half2 distortSample = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, scrolledDistortUV).rg;
                distortOffset = VFXComputeDistortOffset(distortSample, _DistortStrength * (float)streakMult);
                #endif

                // Primary brush body + single-axis stretched flying-white bristle tear
                float2 scrolledMainUV = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy) + distortOffset;
                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV);
                half brushDensity = lerp(mainSample.a, mainSample.r, saturate(_UseMainRAsAlpha));

                float2 scrolledStreakUV = VFXScrollUV(input.uvStreakDist.xy, _StreakScroll.xy) + distortOffset * 0.45;
                half streakNoise = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, scrolledStreakUV).r;

                // Calligraphic head/tail/side ribbon taper
                half ribbonMask = VFXComputeRibbonMask(orientedUV, _HeadFade, _TailFade, _EdgeCutoff);

                // Dry-brush flying-white carving intensifies near the trailing tail
                half tailFactor = saturate((half)(1.0 - orientedUV.x));
                half dryCarve = (half)1.0 - streakNoise;
                half bristleErosion = dryCarve * _StreakStrength * streakMult * ((half)0.45 + tailFactor * _TailDryBrush);
                half inkRaw = saturate(brushDensity * ribbonMask - bristleErosion);

                // Razor-sharp hard-edge calligraphy contrast (prevents muddy gray edges)
                half safeSharp = max(_InkSharpness, (half)0.001);
                half inkMask = smoothstep(_CutoffThreshold, _CutoffThreshold + safeSharp, inkRaw);

                // Outer silhouette rim band so deep black ink still pops vividly in pitch-black dark rooms
                half outerBand = smoothstep(
                    max((half)0.0, _CutoffThreshold - _InkRimWidth),
                    _CutoffThreshold + safeSharp,
                    inkRaw
                );
                half innerCore = smoothstep(
                    _CutoffThreshold + safeSharp,
                    saturate(_CutoffThreshold + _InkRimWidth + safeSharp),
                    inkRaw
                );
                half rimGlowMask = saturate(outerBand - innerCore) * inkMask;

                // Dual-channel accent layer: sharp blade-spine ridge + flying-white tear edge burst
                half spineDist = abs((half)orientedUV.y - _AccentSpinePos);
                half spineMask = (half)1.0 - smoothstep((half)0.0, max(_AccentSpineWidth, (half)0.005), spineDist);
                spineMask *= smoothstep((half)0.0, (half)0.25, (half)orientedUV.x);

                half tearEdgeMask = saturate(smoothstep(_CutoffThreshold, _CutoffThreshold + safeSharp * (half)3.5, inkRaw) - innerCore);
                half accentEnergy = saturate(spineMask * brushDensity + tearEdgeMask * _AccentEdgeWeight * streakNoise);
                half accentMask = smoothstep(_AccentThreshold, _AccentThreshold + safeSharp * (half)2.0, accentEnergy) * inkMask;

                half3 accentRGB = _AccentColor.rgb;
                #ifdef _USE_LUT
                half lutKey = pow(max(accentEnergy, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                half accentPeak = max(max(_AccentColor.r, _AccentColor.g), max(_AccentColor.b, (half)1.0));
                accentRGB = lutSample.rgb * accentPeak;
                #endif

                half accentBoost = max((half)0.0, _AccentIntensity + accentAdd);
                half3 inkRGB = _InkColor.rgb * input.color.rgb;
                inkRGB += _InkRimGlowColor.rgb * (rimGlowMask * _InkRimGlowIntensity);

                half3 finalRGB = lerp(inkRGB, accentRGB * accentBoost * input.color.rgb, accentMask);
                half finalAlpha = inkMask * _InkColor.a * input.color.a;

                #ifdef _USE_DISSOLVE
                float2 scrolledDissolveUV = VFXScrollUV(input.uvDissEyeFog.xy, _DissolveScroll.xy) + distortOffset * 0.5;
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
                finalRGB = lerp(finalRGB, accentRGB * accentBoost * input.color.rgb, edgeMask);
                finalAlpha *= dissolveAlpha;
                #endif

                #ifdef _SOFT_PARTICLES
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(screenUV, input.uvDissEyeFog.z, _SoftParticleFade);
                finalAlpha *= softFade;
                #endif

                finalAlpha = saturate(finalAlpha);

                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                finalRGB = VFXApplyFog(finalRGB, input.uvDissEyeFog.w, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
