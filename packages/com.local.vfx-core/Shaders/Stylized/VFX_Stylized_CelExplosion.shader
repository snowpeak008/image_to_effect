Shader "VFXCore/Stylized Cel Explosion"
{
    Properties
    {
        [Header(Cel Shading Three Tone Palette)]
        [HDR] _HighlightColor ("Highlight Core Color (HDR)", Color) = (2.6, 2.1, 0.95, 1.0)
        [HDR] _MidColor ("Mid Saturated Color (HDR)", Color) = (1.35, 0.36, 0.08, 1.0)
        _ShadowColor ("Shadow Dark Backing Color", Color) = (0.18, 0.05, 0.07, 1.0)
        _ShadowThreshold ("Shadow To Mid Threshold", Range(0.05, 0.85)) = 0.36
        _HighlightThreshold ("Mid To Highlight Threshold", Range(0.15, 0.98)) = 0.72
        _BandSharpness ("Cel Band Sharpness", Range(0.001, 0.25)) = 0.025
        _LightToViewBlend ("Light To View Shading Blend", Range(0.0, 1.0)) = 0.35
        _MainLightTint ("Main Light Color Influence", Range(0.0, 1.0)) = 0.25
        _EmissionIntensity ("Emission Intensity", Range(0.0, 10.0)) = 1.0

        [Header(Surface Detail Pattern)]
        _MainTex ("Detail Noise Texture", 2D) = "gray" {}
        _MainScroll ("Detail UV Scroll (XY)", Vector) = (0.0, -0.35, 0.0, 0.0)
        _DetailShadeStrength ("Detail Influence On Cel Bands", Range(0.0, 0.6)) = 0.22
        _DispShadeInfluence ("Vertex Disp Influence On Cel Bands", Range(0.0, 0.6)) = 0.25

        [Header(Vertex Noise Inflation Displacement)]
        [Toggle(_USE_VERTEX_DISP)] _UseVertexDisp ("Enable Vertex Inflation Displacement", Float) = 1
        _DispTex ("Vertex Displacement Noise Texture", 2D) = "gray" {}
        _DispScroll ("Disp UV Scroll (XY)", Vector) = (0.12, -0.45, 0.0, 0.0)
        _DispAmp ("Vertex Displacement Amplitude", Range(0.0, 1.0)) = 0.14
        _DispFreq ("Procedural Billow Frequency", Range(0.5, 20.0)) = 4.2
        _DispSpeed ("Procedural Billow Speed", Range(-20.0, 20.0)) = 3.2
        _DispTexWeight ("Texture vs Procedural Weight", Range(0.0, 1.0)) = 0.45
        _DispBias ("Radial Swell Offset", Range(-0.5, 0.5)) = 0.04

        [Header(Rim Outline and Daylight Contour)]
        [HDR] _RimOutlineColor ("Rim Outline Color (Dark For Daylight)", Color) = (0.10, 0.02, 0.04, 1.0)
        _RimPower ("Rim Fresnel Power", Range(0.5, 10.0)) = 2.6
        _RimThreshold ("Rim Outline Threshold", Range(0.05, 0.95)) = 0.56
        _RimSharpness ("Rim Outline Sharpness", Range(0.001, 0.3)) = 0.03
        _RimStrength ("Rim Outline Strength", Range(0.0, 1.0)) = 0.92

        [Header(Hard Edge Cartoon Dissolve)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Hard Edge Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (0.05, -0.28, 0.0, 0.0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness (Hard Default)", Range(0.001, 0.3)) = 0.025
        _EdgeWidth ("Scorch Inner Edge Width", Range(0.0, 0.35)) = 0.065
        [HDR] _EdgeColor ("Scorch Inner Edge Color (HDR)", Color) = (3.6, 1.25, 0.2, 1.0)

        [Header(Optional LUT Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT Cel Remapping", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 0
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Optional Cyber Scanline and Glitch)]
        [Toggle(_USE_CYBER_SCANLINE)] _UseCyberScanline ("Enable Cyber Scanlines and Glitch", Float) = 0
        _ScanlineFreq ("Cyber Scanline Frequency", Range(4.0, 160.0)) = 42.0
        _ScanlineIntensity ("Cyber Scanline Intensity", Range(0.0, 1.0)) = 0.50
        _GlitchStrength ("Cyber Glitch Slice Strength", Range(0.0, 1.0)) = 0.42

        [Header(Alpha Clip Soft Particles and Custom1)]
        [Toggle(_ALPHACLIP_ON)] _AlphaClip ("Enable Hard Alpha Clip Cutout", Float) = 0
        _AlphaCutoff ("Alpha Clip Threshold", Range(0.01, 0.99)) = 0.5
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.4
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:DispMult z:GlowAdd w:VOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha, 1=Additive)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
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

            #pragma shader_feature_local _USE_VERTEX_DISP
            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _USE_CYBER_SCANLINE
            #pragma shader_feature_local _ALPHACLIP_ON
            #pragma shader_feature_local _SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_DispTex);     SAMPLER(sampler_DispTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _HighlightColor;
                half4 _MidColor;
                half4 _ShadowColor;
                half _ShadowThreshold;
                half _HighlightThreshold;
                half _BandSharpness;
                half _LightToViewBlend;
                half _MainLightTint;
                half _EmissionIntensity;

                float4 _MainTex_ST;
                float4 _MainScroll;
                half _DetailShadeStrength;
                half _DispShadeInfluence;

                float4 _DispTex_ST;
                float4 _DispScroll;
                float _DispAmp;
                float _DispFreq;
                float _DispSpeed;
                float _DispTexWeight;
                float _DispBias;

                half4 _RimOutlineColor;
                half _RimPower;
                half _RimThreshold;
                half _RimSharpness;
                half _RimStrength;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _DissolveSoftness;
                half _EdgeWidth;
                half4 _EdgeColor;

                half _LutRow;
                half _LutRowCount;
                half _LutPower;

                float _ScanlineFreq;
                half _ScanlineIntensity;
                half _GlitchStrength;

                half _AlphaCutoff;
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
                float4 uvMainDiss : TEXCOORD0; // xy = mainUV, zw = dissolveUV
                float3 positionWS : TEXCOORD1;
                half4 normalDisp  : TEXCOORD2; // xyz = normalWS, w = dispFactor [-1..1]
                float2 eyeFog     : TEXCOORD3; // x = eyeDepth, y = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float ComputeBillowWave(float3 posOS, float freq, float speed)
            {
                float t = _Time.y * speed;
                float w1 = sin(posOS.x * freq + t) * cos(posOS.y * (freq * 1.23) - t * 0.87);
                float w2 = sin(posOS.z * (freq * 0.91) + t * 1.13) * cos((posOS.x + posOS.y) * (freq * 0.67) + t * 0.61);
                return (w1 + w2 * 0.65) * 0.606;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posOS = input.positionOS.xyz;
                float3 safeNormOS = SafeNormalize(input.normalOS);
                float dispFactor = 0.0;

                float dispMult = 1.0;
                float vOffset = 0.0;
                #ifdef _USE_CUSTOM_STREAMS
                dispMult = input.custom1.y;
                vOffset = input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                #ifdef _USE_VERTEX_DISP
                float procWave = ComputeBillowWave(posOS, _DispFreq, _DispSpeed);
                float2 dispUV = VFXScrollUV(TRANSFORM_TEX(input.uv, _DispTex), _DispScroll.xy);
                dispUV.y += vOffset;
                float texNoise = SAMPLE_TEXTURE2D_LOD(_DispTex, sampler_DispTex, dispUV, 0).r * 2.0 - 1.0;
                dispFactor = lerp(procWave, texNoise, saturate(_DispTexWeight));
                float totalOffset = (dispFactor * _DispAmp + _DispBias) * dispMult;
                posOS += safeNormOS * totalOffset;
                #endif

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(safeNormOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalDisp = half4(half3(normInputs.normalWS), (half)dispFactor);
                output.color = input.color;

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex);
                float2 dissolveUV = TRANSFORM_TEX(input.uv, _DissolveTex);
                mainUV.y += vOffset;

                output.uvMainDiss = float4(mainUV, dissolveUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half dissolveAdd = (half)0.0;
                half emissionAdd = (half)0.0;
                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                emissionAdd = (half)input.custom1.z;
                #endif

                half3 normalWS = half3(SafeNormalize(float3(input.normalDisp.xyz)));
                normalWS = IS_FRONT_VFACE(frontFace, normalWS, -normalWS);
                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));

                // Directional main light + view-centric fireball core blend
                // Studio 3D fallback light prevents darkroom zero-light collapse on cel smoke and basalt chunks
                Light mainLight = GetMainLight();
                half3 safeLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(safeLightColor, half3(0.333, 0.333, 0.333));
                half hasMainLight = step((half)0.01, lightEnergy);
                half3 fallbackLightDirWS = normalize(half3(0.45, 0.78, -0.42));
                half3 mainLightDirWS = half3(SafeNormalize(mainLight.direction));
                half3 lightDirWS = normalize(lerp(fallbackLightDirWS, mainLightDirWS, hasMainLight));

                half halfLambert = dot(normalWS, lightDirWS) * (half)0.5 + (half)0.5;
                half viewCore = saturate(dot(normalWS, viewDirWS));
                half shadeBase = lerp(halfLambert, viewCore, saturate(_LightToViewBlend));

                // Surface detail noise + vertex billow height break up cel contours organically
                float2 scrolledMainUV = VFXScrollUV(input.uvMainDiss.xy, _MainScroll.xy);
                #ifdef _USE_CYBER_SCANLINE
                float cyberTimeStep = floor(_Time.y * 8.0);
                float cyberSliceY = floor(input.positionWS.y * 12.0 + cyberTimeStep * 1.37);
                float cyberSliceHash = frac(sin(cyberSliceY * 127.1 + 311.7) * 43758.5453);
                float cyberGlitchGate = step(0.68, cyberSliceHash) * (float)saturate(_GlitchStrength);
                scrolledMainUV.x += (cyberSliceHash * 2.0 - 1.0) * cyberGlitchGate * 0.24;
                #endif
                half detailSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV).r;
                half detailOffset = (detailSample - (half)0.5) * (half)2.0 * _DetailShadeStrength;
                half dispOffset = input.normalDisp.w * _DispShadeInfluence;
                half shadeTerm = saturate(shadeBase + detailOffset + dispOffset);

                // 3-step discrete cel banding with tight smoothstep edge
                half halfSharp = max(_BandSharpness, (half)0.001) * (half)0.5;
                half lowCut = min(_ShadowThreshold, _HighlightThreshold - (half)0.01);
                half highCut = max(_HighlightThreshold, lowCut + (half)0.01);

                half midBand = smoothstep(lowCut - halfSharp, lowCut + halfSharp, shadeTerm);
                half highBand = smoothstep(highCut - halfSharp, highCut + halfSharp, shadeTerm);

                half3 celRGB = lerp(_ShadowColor.rgb, _MidColor.rgb, midBand);
                celRGB = lerp(celRGB, _HighlightColor.rgb, highBand);

                #ifdef _USE_LUT
                // Quantize into 3 clean LUT steps (0.12 -> 0.52 -> 0.92) for instant element swap
                half lutBand = lerp((half)0.12, (half)0.52, midBand);
                lutBand = lerp(lutBand, (half)0.92, highBand);
                half lutKey = pow(max(lutBand, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                half hdrBoost = lerp((half)0.65, (half)1.2, midBand);
                hdrBoost = lerp(hdrBoost, (half)2.2, highBand);
                celRGB = lutSample.rgb * hdrBoost;
                #endif

                // Subtle main light color harmony while preserving vivid dark-room readability
                half3 effectiveLightColor = lerp(half3(1.0, 1.0, 1.0), safeLightColor, hasMainLight);
                half3 lightTint = lerp(half3(1.0, 1.0, 1.0), effectiveLightColor, saturate(_MainLightTint));
                half emission = max((half)0.0, _EmissionIntensity + emissionAdd);
                half3 finalRGB = celRGB * lightTint * input.color.rgb * emission;
                half finalAlpha = _MidColor.a * input.color.a;

                // View-angle hard rim outline (dark contour for bright daylight, or bright rim for dark rooms)
                half fresnel = VFXComputeFresnel(normalWS, viewDirWS, _RimPower, (half)0.0, (half)0.0);
                half rimHalfSharp = max(_RimSharpness, (half)0.001) * (half)0.5;
                half rimMask = smoothstep(_RimThreshold - rimHalfSharp, _RimThreshold + rimHalfSharp, fresnel);
                finalRGB = lerp(finalRGB, _RimOutlineColor.rgb, rimMask * saturate(_RimStrength));

                #ifdef _USE_CYBER_SCANLINE
                // Crisp horizontal holographic scanlines + stepped neon glitch cuts
                half scanWave = (half)(0.5 + 0.5 * sin(input.positionWS.y * _ScanlineFreq + _Time.y * 6.0));
                half sharpScan = smoothstep((half)0.30, (half)0.70, scanWave);
                half scanMod = lerp((half)1.0, lerp((half)0.34, (half)1.16, sharpScan), saturate(_ScanlineIntensity));
                finalRGB *= scanMod;
                half glitchBandMask = (half)cyberGlitchGate;
                half3 glitchNeon = (cyberSliceHash > 0.84) ? half3(0.22, 2.05, 2.65) : half3(2.25, 0.16, 1.65);
                finalRGB = lerp(finalRGB, glitchNeon * lerp((half)0.45, (half)1.0, sharpScan), glitchBandMask * (half)0.52);
                #endif

                // Hard-edge cartoon dissolve with fiery scorch rim
                #ifdef _USE_DISSOLVE
                float2 scrolledDissolveUV = VFXScrollUV(input.uvMainDiss.zw, _DissolveScroll.xy);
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
                finalRGB = lerp(finalRGB, _EdgeColor.rgb * input.color.rgb, edgeMask);
                finalAlpha *= dissolveAlpha;
                #endif

                #ifdef _ALPHACLIP_ON
                clip(finalAlpha - _AlphaCutoff);
                finalAlpha = (half)1.0;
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
