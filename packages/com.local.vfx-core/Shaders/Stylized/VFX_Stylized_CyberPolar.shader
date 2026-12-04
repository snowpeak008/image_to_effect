Shader "VFXCore/Stylized Cyber Polar"
{
    Properties
    {
        [Header(Main Cyber Pattern and Color)]
        [HDR] _BaseColor ("Base Energy Color (HDR)", Color) = (0.2, 1.8, 2.4, 1.0)
        _EmissionIntensity ("Emission Intensity", Range(0.0, 20.0)) = 1.4
        _MainTex ("Cyber Grid or Noise Texture", 2D) = "white" {}
        _MainScroll ("Cartesian UV Scroll (XY)", Vector) = (0.0, -0.5, 0.0, 0.0)
        [Toggle] _UseMainRAsAlpha ("Use Main Red Channel As Alpha", Float) = 1

        [Header(Daylight Contrast Backplate)]
        _BackplateColor ("Dark Backplate Color (Daylight Boost)", Color) = (0.03, 0.06, 0.12, 1.0)
        _BackplateStrength ("Dark Backplate Strength", Range(0.0, 1.0)) = 0.35

        [Header(Polar Coordinate UV Transform)]
        [Toggle(_USE_POLAR_UV)] _UsePolarUV ("Enable Polar Coordinate UV", Float) = 1
        _PolarCenter ("Polar Center UV (XY)", Vector) = (0.5, 0.5, 0.0, 0.0)
        _PolarRadialScale ("Polar Radial Scale", Range(0.1, 16.0)) = 1.0
        _PolarAngularScale ("Polar Angular Repeat (Integer Best)", Range(1.0, 24.0)) = 4.0
        _PolarScroll ("Polar Scroll (X=Radial, Y=Spin)", Vector) = (-1.2, 0.15, 0.0, 0.0)
        _InnerRadius ("Radial Ring Inner Radius", Range(0.0, 0.98)) = 0.12
        _OuterRadius ("Radial Ring Outer Radius", Range(0.05, 1.0)) = 0.96
        _RadialEdgeSoftness ("Radial Ring Edge Softness", Range(0.005, 0.5)) = 0.10

        [Header(Cyber Scanlines)]
        [Toggle(_USE_SCANLINES)] _UseScanlines ("Enable Cyber Scanlines", Float) = 1
        _ScanlineFreq ("Scanline Frequency", Range(2.0, 240.0)) = 56.0
        _ScanlineSpeed ("Scanline Scroll Speed", Range(-20.0, 20.0)) = 4.0
        _ScanlineIntensity ("Scanline Modulation Intensity", Range(0.0, 1.0)) = 0.38
        [Toggle] _ScanlineRadialMode ("Radial Concentric Scanlines", Float) = 0

        [Header(RGB Chromatic Dispersion and Glitch)]
        [Toggle(_USE_GLITCH)] _UseGlitch ("Enable RGB Dispersion and Glitch", Float) = 1
        _ChromaticOffset ("RGB Chromatic Offset", Range(0.0, 0.15)) = 0.018
        _GlitchStrength ("Glitch Displacement Strength", Range(0.0, 1.0)) = 0.25
        _GlitchFrequency ("Glitch Slice Frequency", Range(1.0, 64.0)) = 16.0
        _GlitchSpeed ("Glitch Pulse Speed", Range(0.0, 30.0)) = 9.0

        [Header(Dissolve and Digital Burn Edge)]
        [Toggle(_USE_DISSOLVE)] _UseDissolve ("Enable Dissolve", Float) = 1
        _DissolveTex ("Dissolve Noise Texture", 2D) = "white" {}
        _DissolveScroll ("Dissolve UV Scroll (XY)", Vector) = (-0.6, 0.2, 0.0, 0.0)
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Dissolve Softness", Range(0.002, 0.4)) = 0.035
        _EdgeWidth ("Burn Edge Width", Range(0.0, 0.35)) = 0.06
        [HDR] _EdgeColor ("Burn Edge Color (HDR)", Color) = (3.0, 0.35, 1.8, 1.0)

        [Header(Optional LUT Remapping 256x4)]
        [Toggle(_USE_LUT)] _UseLut ("Enable 256x4 LUT Remapping", Float) = 0
        [NoScaleOffset] _LutTex ("LUT Texture (256x4)", 2D) = "white" {}
        _LutRow ("LUT Row Index (0=Top)", Float) = 1
        _LutRowCount ("LUT Total Rows", Float) = 4
        _LutPower ("LUT Gradient Power", Range(0.1, 4.0)) = 1.0

        [Header(Soft Particles and Custom1)]
        [Toggle(_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 1
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.45
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:Dissolve y:GlitchMult z:GlowAdd w:RadialOffset)", Float) = 0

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

            #pragma shader_feature_local _USE_POLAR_UV
            #pragma shader_feature_local _USE_SCANLINES
            #pragma shader_feature_local _USE_GLITCH
            #pragma shader_feature_local _USE_DISSOLVE
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);
            TEXTURE2D(_LutTex);      SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _EmissionIntensity;
                float4 _MainTex_ST;
                float4 _MainScroll;
                half _UseMainRAsAlpha;

                half4 _BackplateColor;
                half _BackplateStrength;

                float4 _PolarCenter;
                float _PolarRadialScale;
                float _PolarAngularScale;
                float4 _PolarScroll;
                half _InnerRadius;
                half _OuterRadius;
                half _RadialEdgeSoftness;

                float _ScanlineFreq;
                float _ScanlineSpeed;
                half _ScanlineIntensity;
                half _ScanlineRadialMode;

                float _ChromaticOffset;
                float _GlitchStrength;
                float _GlitchFrequency;
                float _GlitchSpeed;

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
                float4 uvRawMain  : TEXCOORD0; // xy = raw UV [0..1], zw = tiled main UV
                float4 uvDissEye  : TEXCOORD1; // xy = tiled dissolve UV, z = eyeDepth, w = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD2;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float CyberHash11(float p)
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
                output.positionCS = posInputs.positionCS;
                output.color = input.color;

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex);
                float2 dissolveUV = TRANSFORM_TEX(input.uv, _DissolveTex);

                #ifdef _USE_CUSTOM_STREAMS
                output.custom1 = input.custom1;
                #endif

                output.uvRawMain = float4(input.uv, mainUV);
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
                float glitchMult = 1.0;
                half emissionAdd = (half)0.0;
                float radialOffset = 0.0;

                #ifdef _USE_CUSTOM_STREAMS
                dissolveAdd = (half)input.custom1.x;
                glitchMult = max(0.0, input.custom1.y);
                emissionAdd = (half)input.custom1.z;
                radialOffset = input.custom1.w;
                #endif

                float2 rawUV = input.uvRawMain.xy;
                float2 centered = rawUV - _PolarCenter.xy;
                float radius = length(centered) * 2.0;

                // Seamless polar coordinate conversion with branch-free atan2 mip-seam suppression
                float2 sampleUV = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy);
                sampleUV.x += radialOffset;
                float2 ddxSample = ddx(sampleUV);
                float2 ddySample = ddy(sampleUV);
                half radialMask = (half)1.0;

                #ifdef _USE_POLAR_UV
                float angleA = atan2(centered.y, centered.x) / 6.2831853 + 0.5;
                float angleB = frac(angleA + 0.5);

                float2 polarA = float2(radius * _PolarRadialScale, angleA * _PolarAngularScale);
                float2 polarB = float2(radius * _PolarRadialScale, angleB * _PolarAngularScale);

                float2 ddxA = ddx(polarA);
                float2 ddyA = ddy(polarA);
                float2 ddxB = ddx(polarB);
                float2 ddyB = ddy(polarB);

                // Pick whichever angular wrap has smaller screen derivative to eliminate the +-PI seam
                float2 polarDDX = (abs(ddxA.y) < abs(ddxB.y)) ? ddxA : ddxB;
                float2 polarDDY = (abs(ddyA.y) < abs(ddyB.y)) ? ddyA : ddyB;

                sampleUV = VFXScrollUV(polarA * _MainTex_ST.xy + _MainTex_ST.zw, _PolarScroll.xy);
                sampleUV.x += radialOffset;
                ddxSample = polarDDX * _MainTex_ST.xy;
                ddySample = polarDDY * _MainTex_ST.xy;

                half safeSoft = max(_RadialEdgeSoftness, (half)0.002);
                half innerMask = (_InnerRadius > (half)1e-4)
                    ? smoothstep(_InnerRadius - safeSoft, _InnerRadius + safeSoft, (half)radius)
                    : (half)1.0;
                half outerMask = (half)1.0 - smoothstep(_OuterRadius - safeSoft, _OuterRadius + safeSoft, (half)radius);
                radialMask = saturate(innerMask * outerMask);
                #endif

                // Glitch slice offset & chromatic aberration shift
                float2 glitchShift = float2(0.0, 0.0);
                float caAmount = 0.0;
                #ifdef _USE_GLITCH
                float timeStep = floor(_Time.y * max(_GlitchSpeed, 0.01));
                float sliceCoord = floor(rawUV.y * max(_GlitchFrequency, 1.0));
                float sliceRand = CyberHash11(sliceCoord + timeStep * 17.31);
                float pulseGate = step(0.62, CyberHash11(timeStep * 7.13));
                float bandActive = step(0.55, sliceRand) * pulseGate;
                float jitterDir = sliceRand * 2.0 - 1.0;
                float glitchAmt = _GlitchStrength * glitchMult * bandActive;
                glitchShift = float2(jitterDir * glitchAmt * 0.18, 0.0);
                caAmount = (_ChromaticOffset + glitchAmt * 0.045) * glitchMult;
                #endif

                float2 baseUV = sampleUV + glitchShift;
                half4 centerSample = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, baseUV, ddxSample, ddySample);
                half3 mainRGB = centerSample.rgb;
                half baseAlpha = lerp(centerSample.a, centerSample.r, saturate(_UseMainRAsAlpha));

                #ifdef _USE_GLITCH
                if (caAmount > 1e-5)
                {
                    float2 caVec = float2(caAmount, caAmount * 0.25);
                    half4 sampleR = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, baseUV + caVec, ddxSample, ddySample);
                    half4 sampleB = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, baseUV - caVec, ddxSample, ddySample);
                    mainRGB = half3(sampleR.r, centerSample.g, sampleB.b);
                    half alphaR = lerp(sampleR.a, sampleR.r, saturate(_UseMainRAsAlpha));
                    half alphaB = lerp(sampleB.a, sampleB.b, saturate(_UseMainRAsAlpha));
                    baseAlpha = max(baseAlpha, max(alphaR, alphaB) * (half)0.85);
                }
                #endif

                // Scanline modulation (horizontal holographic or concentric radial rings)
                half scanMod = (half)1.0;
                #ifdef _USE_SCANLINES
                float scanAxis = (_ScanlineRadialMode > (half)0.5) ? radius : rawUV.y;
                half scanWave = (half)(0.5 + 0.5 * sin(scanAxis * _ScanlineFreq * 6.2831853 + _Time.y * _ScanlineSpeed));
                half sharpScan = smoothstep((half)0.2, (half)0.8, scanWave);
                scanMod = lerp((half)1.0, sharpScan, saturate(_ScanlineIntensity));
                #endif

                half3 energyRGB = mainRGB;
                #ifdef _USE_LUT
                half luma = dot(mainRGB, half3(0.299, 0.587, 0.114));
                half lutKey = pow(max(luma, (half)1e-4), _LutPower);
                half4 lutSample = VFXSampleLUT(TEXTURE2D_ARGS(_LutTex, sampler_LutTex), lutKey, _LutRow, _LutRowCount);
                energyRGB = lutSample.rgb;
                #endif

                half emission = max((half)0.0, _EmissionIntensity + emissionAdd);
                half3 litCyberRGB = energyRGB * _BaseColor.rgb * input.color.rgb * emission * scanMod;

                // Daylight contrast backplate ensures cyber holograms stay crisp over bright white skies & floors
                half energyLuma = saturate(dot(mainRGB, half3(0.299, 0.587, 0.114)) * scanMod);
                half isAdditive = step(abs(_DstBlend - 1.0), 0.5);
                half backplateWeight = saturate(_BackplateStrength) * ((half)1.0 - isAdditive);
                half strongBackplate = smoothstep((half)0.50, (half)0.85, backplateWeight);

                // Crisp neon-over-obsidian-tech separation: dark grooves stay deep indigo-black, glowing traces stay vivid
                half neonMask = lerp(saturate(energyLuma + (half)0.22), smoothstep((half)0.16, (half)0.74, energyLuma), strongBackplate);
                half3 backedRGB = lerp(_BackplateColor.rgb, litCyberRGB, neonMask);
                half3 finalRGB = lerp(litCyberRGB, backedRGB, backplateWeight);

                // When _BackplateStrength > 0.5, reinforce solid dark backplate alpha (0.85~0.95) across non-transparent pattern footprint
                half solidFootprint = smoothstep((half)0.04, (half)0.26, baseAlpha);
                half boostedBackAlpha = lerp(baseAlpha * backplateWeight * (half)0.85, solidFootprint * (half)0.93, strongBackplate);
                half patternAlpha = saturate(max(baseAlpha * scanMod, boostedBackAlpha));
                half finalAlpha = patternAlpha * radialMask * _BaseColor.a * input.color.a;

                #ifdef _USE_DISSOLVE
                #ifdef _USE_POLAR_UV
                float2 dissUV = polarA * _DissolveTex_ST.xy + _DissolveTex_ST.zw;
                float2 scrolledDissUV = VFXScrollUV(dissUV, _DissolveScroll.xy) + glitchShift * 0.5;
                half dissolveNoise = SAMPLE_TEXTURE2D_GRAD(
                    _DissolveTex,
                    sampler_DissolveTex,
                    scrolledDissUV,
                    polarDDX * _DissolveTex_ST.xy,
                    polarDDY * _DissolveTex_ST.xy
                ).r;
                #else
                float2 scrolledDissUV = VFXScrollUV(input.uvDissEye.xy, _DissolveScroll.xy) + glitchShift * 0.5;
                half dissolveNoise = SAMPLE_TEXTURE2D(_DissolveTex, sampler_DissolveTex, scrolledDissUV).r;
                #endif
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
                finalRGB = VFXApplyFog(finalRGB, input.uvDissEye.w, isAdditive);

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
