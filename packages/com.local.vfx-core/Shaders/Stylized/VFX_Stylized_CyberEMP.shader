Shader "VFXCore/Stylized Cyber EMP"
{
    Properties
    {
        [Header(Main EMP Arc and Glitch Pattern)]
        [HDR] _BaseColor ("Primary Electric Energy Color (HDR)", Color) = (0.20, 1.95, 2.85, 1.0)
        [HDR] _SecondaryColor ("Secondary Glitch Accent Color (HDR)", Color) = (2.50, 0.22, 1.75, 1.0)
        _EmissionIntensity ("Base Emission Intensity", Range(0.0, 16.0)) = 1.35
        _MainTex ("EMP Arc / Glitch Pattern Texture", 2D) = "white" {}
        _MainScroll ("Main UV Scroll (XY)", Vector) = (0.0, -0.65, 0.0, 0.0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Alpha", Float) = 1
        _MainOpacity ("Pattern Body Opacity", Range(0.0, 2.0)) = 1.0

        [Header(Daylight Deep Navy Contrast Backing)]
        _DarkCoreTint ("Dark Core Backing Tint (Daylight Guard)", Color) = (0.02, 0.075, 0.16, 1.0)
        _DarkCoreOpacity ("Dark Core Backing Opacity", Range(0.0, 1.0)) = 0.42

        [Header(Stepped FPS Block Glitch Slicing)]
        _GlitchStepFps ("Glitch Stepped FPS", Range(1.0, 60.0)) = 16.0
        _GlitchSliceCount ("Horizontal Glitch Slice Count", Range(2.0, 64.0)) = 18.0
        _GlitchStrength ("Block Glitch Slice Strength", Range(0.0, 1.0)) = 0.42
        _GlitchThreshold ("Glitch Active Band Threshold", Range(0.1, 0.95)) = 0.60
        [Toggle] _GlitchUseWorldY ("Slice Along World Y (3D Sphere Mode)", Float) = 0

        [Header(RGB Chromatic Separation and High Freq Flicker)]
        _ChromaticOffset ("RGB Chromatic Offset", Range(0.0, 0.15)) = 0.024
        _FlickerFreq ("Square Wave Flicker Frequency (Hz)", Range(0.0, 60.0)) = 24.0
        _FlickerAmount ("Square Wave Flicker Depth", Range(0.0, 1.0)) = 0.26

        [Header(Plasma Fresnel Rim and Hex Crest Pulse)]
        [HDR] _RimColor ("Plasma Rim Color (HDR)", Color) = (0.28, 2.45, 3.35, 1.0)
        _RimPower ("Plasma Rim Fresnel Power", Range(0.5, 10.0)) = 3.0
        _RimIntensity ("Plasma Rim Intensity", Range(0.0, 8.0)) = 1.45
        [Toggle(_USE_HEX_GRID)] _UseHexGrid ("Enable Rim Crest Hex Grid Pulse", Float) = 1
        _HexTex ("Hex Tech Grid Texture", 2D) = "black" {}
        _HexScroll ("Hex Grid UV Scroll (XY)", Vector) = (0.0, -0.35, 0.0, 0.0)
        _HexIntensity ("Hex Crest Pulse Intensity", Range(0.0, 8.0)) = 1.65
        _HexRimBias ("Hex Concentration On Rim Crest", Range(0.0, 1.0)) = 0.78

        [Header(Optional Screen Space EMP Shockwave Refraction)]
        [Toggle(_USE_SCREEN_REFRACT)] _UseScreenRefract ("Enable Screen Space EMP Refraction", Float) = 0
        _RefractStrength ("Screen Refraction Distortion Strength", Range(0.0, 0.18)) = 0.045
        _RefractChromatic ("Screen Refraction RGB Split", Range(0.0, 0.03)) = 0.008
        _RefractFresnelPower ("Refraction Shell Fresnel Power", Range(0.25, 6.0)) = 1.65
        _RefractInteriorOpacity ("Refracted Interior Visibility", Range(0.0, 1.0)) = 0.92

        [Header(Digital Dissolve)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Digital Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (0.0, -0.4, 0.0, 0.0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.002, 0.35)) = 0.03
        _EdgeWidth ("Digital Burn Edge Width", Range(0.0, 0.35)) = 0.06
        [HDR] _EdgeColor ("Digital Burn Edge Color (HDR)", Color) = (3.0, 0.30, 1.95, 1.0)

        [Header(Soft Particles and Custom1)]
        [Toggle(_USE_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.40
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:GlitchMult z:RimBoost w:UVOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha, 1=Additive)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (0=Off, 2=Back, 1=Front)", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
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

            #pragma shader_feature_local _USE_HEX_GRID
            #pragma shader_feature_local _USE_SCREEN_REFRACT
            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _USE_SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #ifdef _USE_SCREEN_REFRACT
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_HexTex);      SAMPLER(sampler_HexTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondaryColor;
                half _EmissionIntensity;
                float4 _MainTex_ST;
                float4 _MainScroll;
                half _UseMainRAsAlpha;
                half _MainOpacity;

                half4 _DarkCoreTint;
                half _DarkCoreOpacity;

                float _GlitchStepFps;
                float _GlitchSliceCount;
                float _GlitchStrength;
                float _GlitchThreshold;
                half _GlitchUseWorldY;

                float _ChromaticOffset;
                float _FlickerFreq;
                half _FlickerAmount;

                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
                float4 _HexTex_ST;
                float4 _HexScroll;
                half _HexIntensity;
                half _HexRimBias;

                float _RefractStrength;
                float _RefractChromatic;
                half _RefractFresnelPower;
                half _RefractInteriorOpacity;

                float4 _DissolveTex_ST;
                float4 _DissolveScroll;
                half _DissolveAmount;
                half _DissolveSoftness;
                half _EdgeWidth;
                half4 _EdgeColor;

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
                float4 uvRawMain  : TEXCOORD0; // xy = raw UV [0..1], zw = mainUV
                float4 uvHexDiss  : TEXCOORD1; // xy = hexUV, zw = dissolveUV
                float3 positionWS : TEXCOORD2;
                half3 normalWS    : TEXCOORD3;
                float2 eyeFog     : TEXCOORD4; // x = eyeDepth, y = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD5;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float EMPHash11(float p)
            {
                return frac(sin(p * 127.1 + 311.7) * 43758.5453);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(SafeNormalize(input.normalOS));

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = half3(normInputs.normalWS);
                output.color = input.color;

                float uvOffset = 0.0;
                #ifdef _USE_CUSTOM_STREAMS
                uvOffset = input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex) + float2(uvOffset, 0.0);
                float2 hexUV = TRANSFORM_TEX(input.uv, _HexTex) + float2(0.0, uvOffset);
                float2 dissolveUV = TRANSFORM_TEX(input.uv, _DissolveTex);

                output.uvRawMain = float4(input.uv, mainUV);
                output.uvHexDiss = float4(hexUV, dissolveUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half dissolveAdd = (half)0.0;
                float glitchMult = 1.0;
                half rimBoost = (half)0.0;

                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                glitchMult = max(0.0, input.custom1.y);
                rimBoost = (half)input.custom1.z;
                #endif

                half3 normalWS = half3(SafeNormalize(float3(input.normalWS)));
                normalWS = IS_FRONT_VFACE(frontFace, normalWS, -normalWS);
                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));

                // 1. Stepped digital glitch clock (default 16fps stutter)
                float safeFps = max(_GlitchStepFps, 1.0);
                float glitchTime = floor(_Time.y * safeFps) / safeFps;

                // 2. Horizontal block glitch slicing (UV.y for flat arcs/slices or World Y for 3D EMP spheres)
                float sliceSource = (_GlitchUseWorldY > (half)0.5) ? input.positionWS.y : input.uvRawMain.y;
                float sliceIndex = floor(sliceSource * max(_GlitchSliceCount, 1.0));
                float sliceHash = EMPHash11(sliceIndex + glitchTime * 37.13);
                float sliceGate = step(_GlitchThreshold, sliceHash);
                float sliceSigned = sliceHash * 2.0 - 1.0;

                float activeGlitch = saturate(_GlitchStrength * glitchMult) * sliceGate;
                float2 glitchShift = float2(sliceSigned * activeGlitch * 0.22, 0.0);

                // High-frequency square-wave digital flicker
                float flickerPhase = frac(_Time.y * max(_FlickerFreq, 0.0) + sliceHash * 0.5);
                half squareFlicker = (_FlickerFreq > 0.01) ? (half)step(0.42, flickerPhase) : (half)1.0;
                half flickerMod = lerp((half)1.0, lerp((half)0.35, (half)1.25, squareFlicker), saturate(_FlickerAmount));

                // 3. 3-Channel RGB chromatic dispersion on _MainTex
                float2 scrolledMainUV = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy) + glitchShift;
                float caAmt = (_ChromaticOffset + activeGlitch * 0.032) * glitchMult;
                float2 caVec = float2(caAmt, caAmt * 0.18);

                half4 sampleG = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV);
                half4 sampleR = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV + caVec);
                half4 sampleB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, scrolledMainUV - caVec);

                half alphaG = lerp(sampleG.a, sampleG.r, saturate(_UseMainRAsAlpha));
                half alphaR = lerp(sampleR.a, sampleR.r, saturate(_UseMainRAsAlpha));
                half alphaB = lerp(sampleB.a, sampleB.b, saturate(_UseMainRAsAlpha));
                half3 straightAlphaRGB = half3(sampleR.r * sampleR.a, sampleG.g * sampleG.a, sampleB.b * sampleB.a);
                half3 dispersedRGB = lerp(straightAlphaRGB, half3(sampleR.r, sampleG.g, sampleB.b), saturate(_UseMainRAsAlpha));
                half mainAlpha = saturate(max(alphaG, max(alphaR, alphaB) * (half)0.88) * _MainOpacity);

                // Separate cyan / magenta / electric-white chromatic color tinting (keep solid cores saturated, concentrate magenta/blue split on CA fringes)
                half caEdgeR = saturate(dispersedRGB.r - dispersedRGB.g * (half)0.65);
                half caEdgeB = saturate(dispersedRGB.b - dispersedRGB.g * (half)0.65);
                half3 chromaColor = dispersedRGB.g * _BaseColor.rgb
                                  + caEdgeR * _SecondaryColor.rgb * (half)1.20
                                  + caEdgeB * lerp(_BaseColor.rgb, half3(0.45, 1.35, 2.55), (half)0.55) * (half)0.95;
                half3 patternEnergy = chromaColor * (half)0.78 * max((half)0.0, _EmissionIntensity + rimBoost) * flickerMod;

                // Accentuate active horizontal glitch strip bursts
                half3 glitchStripTint = (sliceHash > 0.80) ? _SecondaryColor.rgb : _RimColor.rgb;
                patternEnergy = lerp(patternEnergy, glitchStripTint * (half)1.35 * flickerMod, (half)activeGlitch * (half)0.45);

                // 4. Fresnel plasma rim + optional hex tech grid crest pulse
                half ndotv = saturate(dot(normalWS, viewDirWS));
                half plasmaRim = VFXComputeFresnel(normalWS, viewDirWS, _RimPower, (half)0.0, (half)0.0);
                half3 rimGlow = _RimColor.rgb * (plasmaRim * max((half)0.0, _RimIntensity + rimBoost)) * flickerMod;

                half hexPulseMask = (half)0.0;
                half3 hexGlow = half3(0.0, 0.0, 0.0);
                #ifdef _USE_HEX_GRID
                float2 scrolledHexUV = VFXScrollUV(input.uvHexDiss.xy, _HexScroll.xy) + glitchShift * 0.6;
                half4 hexTexSample = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, scrolledHexUV);
                half hexSample = hexTexSample.r * hexTexSample.a;
                half hexSpatialGate = lerp((half)1.0, saturate(plasmaRim * (half)1.65 + (half)activeGlitch * (half)0.65), saturate(_HexRimBias));
                hexPulseMask = saturate(hexSample * hexSpatialGate);
                half3 hexColor = lerp(_RimColor.rgb, _SecondaryColor.rgb, (half)activeGlitch * (half)0.55);
                hexGlow = hexColor * (hexPulseMask * _HexIntensity * flickerMod);
                #endif

                half3 electricRGB = (patternEnergy + rimGlow + hexGlow) * input.color.rgb;
                half rimAlphaContrib = plasmaRim * saturate(_RimIntensity) * (half)0.88;
                half electricEnergyAlpha = saturate(max(mainAlpha, max(rimAlphaContrib, hexPulseMask * (half)0.82)));

                // 5. Daylight dark electric-navy backing + optional screen-space EMP refraction shell
                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                half3 finalRGB = electricRGB;
                half finalAlpha = electricEnergyAlpha;

                #ifdef _USE_SCREEN_REFRACT
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                float2 edgeDist = min(screenUV, 1.0 - screenUV);
                float borderGuard = saturate(min(edgeDist.x, edgeDist.y) * 16.0);

                // Shell refraction intensifies toward shockwave rim & fades cleanly at screen borders
                half refractShell = (half)pow(max((half)1.0 - ndotv, (half)1e-4), max(_RefractFresnelPower, (half)0.25));
                float2 viewNormalXY = mul((float3x3)UNITY_MATRIX_V, float3(normalWS)).xy;
                float2 noiseKick = float2(sampleG.r - 0.5, sampleG.g - 0.5) * 0.35 + glitchShift * 1.4;
                float2 refractOffset = (viewNormalXY * (float)refractShell + noiseKick)
                                     * (_RefractStrength * glitchMult * borderGuard * (float)input.color.a);

                float2 refractedUV = clamp(screenUV + refractOffset, float2(0.001, 0.001), float2(0.999, 0.999));
                float2 screenCaShift = (viewNormalXY + float2(sliceSigned * 0.25, 0.0))
                                     * (_RefractChromatic * glitchMult * borderGuard);
                float2 uvR = clamp(refractedUV + screenCaShift, float2(0.001, 0.001), float2(0.999, 0.999));
                float2 uvB = clamp(refractedUV - screenCaShift, float2(0.001, 0.001), float2(0.999, 0.999));

                half3 refractedScene;
                refractedScene.r = (half)SampleSceneColor(uvR).r;
                refractedScene.g = (half)SampleSceneColor(refractedUV).g;
                refractedScene.b = (half)SampleSceneColor(uvB).b;

                // Apply deep electric-navy backing onto plasma rim shoulder & hex pulse crests, then lerp (not additive!) to prevent Daylight whiteout
                half rimBackingShoulder = (half)pow(max(plasmaRim, (half)1e-4), (half)0.65);
                half crestBacking = saturate(rimBackingShoulder * (half)1.15 + hexPulseMask * (half)0.95) * _DarkCoreOpacity * ((half)1.0 - isAdditive);
                half3 backedScene = lerp(refractedScene, _DarkCoreTint.rgb, crestBacking);
                half energyBlend = smoothstep((half)0.18, (half)0.86, electricEnergyAlpha) * (half)0.84;
                half3 refractedComposite = lerp(backedScene, electricRGB, energyBlend);
                finalRGB = lerp(refractedComposite, electricRGB, isAdditive);
                finalAlpha = lerp(saturate(max(_RefractInteriorOpacity * saturate(refractShell + (half)0.25), max(electricEnergyAlpha, crestBacking * (half)0.92))), electricEnergyAlpha, isAdditive);
                #else
                // Flat EMP arcs / glitch slices: restrained deep navy backing keeps knife-sharp contrast over bright daylight sky
                half darkBackWeight = saturate(_DarkCoreOpacity) * ((half)1.0 - isAdditive);
                half energyLuma = saturate(dot(dispersedRGB, half3(0.299, 0.587, 0.114)) + plasmaRim * (half)0.6 + hexPulseMask * (half)0.5);
                half3 daylightBacked = lerp(_DarkCoreTint.rgb, electricRGB, smoothstep((half)0.22, (half)0.82, energyLuma));
                finalRGB = lerp(electricRGB, daylightBacked, darkBackWeight);
                half backedFootprint = smoothstep((half)0.03, (half)0.22, electricEnergyAlpha) * darkBackWeight * (half)0.94;
                finalAlpha = saturate(max(electricEnergyAlpha, backedFootprint));
                #endif

                finalAlpha *= _BaseColor.a * input.color.a;

                // 6. Optional digital dissolve with hot magenta/cyan burn edge
                #ifdef _USE_DISSOLVE
                float2 scrolledDissUV = VFXScrollUV(input.uvHexDiss.zw, _DissolveScroll.xy) + glitchShift * 0.5;
                half dissolveNoise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, scrolledDissUV).r;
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

                #ifdef _USE_SOFT_PARTICLES
                float2 spScreenUV = GetNormalizedScreenSpaceUV(input.positionCS.xy);
                half softFade = VFXComputeSoftParticleFade(spScreenUV, input.eyeFog.x, _SoftParticleFade);
                finalAlpha *= softFade;
                #endif

                finalAlpha = saturate(finalAlpha);
                finalRGB = VFXApplyFog(finalRGB, input.eyeFog.y, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
