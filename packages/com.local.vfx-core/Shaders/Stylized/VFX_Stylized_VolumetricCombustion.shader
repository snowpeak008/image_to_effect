Shader "VFXCore/Stylized Volumetric Combustion"
{
    Properties
    {
        [Header(Volumetric Smoke Outer Shell)]
        _SmokeLitColor ("Smoke Lit Color (Warm Charcoal)", Color) = (0.227, 0.200, 0.188, 1.0)
        _SmokeShadowColor ("Smoke Shadow Color (Deep Soot)", Color) = (0.051, 0.043, 0.043, 1.0)
        _SmokeAmbientStrength ("Hemisphere Ambient Fill", Range(0.0, 1.0)) = 0.34
        _SmokeRimScatter ("Soft Volumetric Rim Scatter", Range(0.0, 1.0)) = 0.22
        _MainLightTint ("Main Light Color Influence", Range(0.0, 1.0)) = 0.32
        _SmokeOpacity ("Smoke Density Opacity", Range(0.0, 2.0)) = 0.96

        [Header(Blackbody Core Inside Smoke)]
        [HDR] _EmberColor ("Blackbody Deep Ember Color", Color) = (0.431, 0.047, 0.016, 1.0)
        [HDR] _LavaColor ("Blackbody Molten Lava Orange (HDR)", Color) = (2.65, 0.56, 0.06, 1.0)
        [HDR] _WhiteHotColor ("Blackbody White Hot Core (HDR)", Color) = (5.40, 4.75, 3.35, 1.0)
        _CoolProgress ("Combustion Cooling Progress (0=Detonate 1=Smoke)", Range(0.0, 1.0)) = 0.15
        _HeatIntensity ("Core Heat Intensity", Range(0.0, 4.0)) = 1.65
        _CorePower ("Core Depth Concentration Power", Range(0.5, 8.0)) = 1.85
        _InternalScatter ("Internal Fire Scatter Into Smoke", Range(0.0, 1.5)) = 0.45

        [Header(Turbulent Smoke and Combustion Noise)]
        _MainTex ("Turbulent Smoke Noise Texture", 2D) = "gray" {}
        _MainScroll ("Primary Noise Scroll (XY)", Vector) = (0.04, -0.32, 0.0, 0.0)
        _SecondaryScroll ("Secondary Billow Scroll (XY)", Vector) = (-0.07, -0.19, 0.0, 0.0)
        _NoiseContrast ("Combustion Crevice Contrast", Range(0.4, 3.5)) = 1.35
        _NormalBillowPerturb ("Smoke Fold Shading Perturbation", Range(0.0, 0.6)) = 0.28

        [Header(Soft Smoke Dissipation)]
        _DissolveAmount ("Smoke Dissipation Amount", Range(0.0, 1.0)) = 0.0
        _DissolveSoftness ("Smoke Soft Edge Feather", Range(0.04, 0.55)) = 0.24
        _CoolToDissolveLink ("Auto Smoke Dissolve At Late Cooling", Range(0.0, 1.0)) = 0.55
        _EdgeSoftFade ("Sphere Grazing Edge Softness", Range(0.0, 1.0)) = 0.32

        [Header(Quad Billboard 3D Sphere Normal Synthesis)]
        [Toggle(_USE_BILLBOARD_SPHERE_NORMAL)] _UseBillboardSphereNormal ("Map Quad Billboard To 3D Sphere Normal", Float) = 0
        _BillboardEdgeStart ("Billboard Soft Radial Feather Start", Range(0.1, 0.95)) = 0.48

        [Header(Optional 3D Vertex Turbulence Displacement)]
        [Toggle(_USE_VERTEX_DISP)] _UseVertexDisp ("Enable 3D Smoke Vertex Turbulence", Float) = 0
        _DispTex ("Vertex Turbulence Noise Texture", 2D) = "gray" {}
        _DispScroll ("Disp UV Scroll (XY)", Vector) = (0.10, -0.38, 0.0, 0.0)
        _DispAmp ("Vertex Turbulence Amplitude", Range(0.0, 1.0)) = 0.16
        _DispFreq ("Procedural Billow Frequency", Range(0.5, 20.0)) = 3.8
        _DispSpeed ("Procedural Billow Speed", Range(-20.0, 20.0)) = 2.6
        _DispTexWeight ("Texture vs Procedural Weight", Range(0.0, 1.0)) = 0.50
        _DispBias ("Radial Swell Offset", Range(-0.5, 0.5)) = 0.03

        [Header(Soft Particles and Custom1)]
        [Toggle(_USE_SOFT_PARTICLES)] _UseSoftParticles ("Enable Soft Particles", Float) = 0
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.0, 5.0)) = 0.45
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:CoolProgress y:DispMult z:HeatBoost w:UVOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10=Alpha Recommended)", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (2=Back Mesh, 0=Off Billboard)", Float) = 2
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

            #pragma shader_feature_local _USE_BILLBOARD_SPHERE_NORMAL
            #pragma shader_feature_local _USE_VERTEX_DISP
            #pragma shader_feature_local _USE_SOFT_PARTICLES
            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #ifdef _USE_SOFT_PARTICLES
                #define VFX_USE_DEPTH_TEXTURE
            #endif

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_DispTex); SAMPLER(sampler_DispTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _SmokeLitColor;
                half4 _SmokeShadowColor;
                half _SmokeAmbientStrength;
                half _SmokeRimScatter;
                half _MainLightTint;
                half _SmokeOpacity;

                half4 _EmberColor;
                half4 _LavaColor;
                half4 _WhiteHotColor;
                half _CoolProgress;
                half _HeatIntensity;
                half _CorePower;
                half _InternalScatter;

                float4 _MainTex_ST;
                float4 _MainScroll;
                float4 _SecondaryScroll;
                half _NoiseContrast;
                half _NormalBillowPerturb;

                half _DissolveAmount;
                half _DissolveSoftness;
                half _CoolToDissolveLink;
                half _EdgeSoftFade;

                half _BillboardEdgeStart;

                float4 _DispTex_ST;
                float4 _DispScroll;
                float _DispAmp;
                float _DispFreq;
                float _DispSpeed;
                float _DispTexWeight;
                float _DispBias;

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
                float3 positionWS : TEXCOORD1;
                half4 normalDisp  : TEXCOORD2; // xyz = normalWS, w = dispFactor [-1..1]
                float2 eyeFog     : TEXCOORD3; // x = eyeDepth, y = fogFactor
                #ifdef _USE_CUSTOM_STREAMS
                float4 custom1    : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float ComputeSmokeBillow(float3 posOS, float freq, float speed)
            {
                float t = _Time.y * speed;
                float w1 = sin(posOS.x * freq + t) * cos(posOS.y * (freq * 1.19) - t * 0.83);
                float w2 = sin(posOS.z * (freq * 0.93) + t * 1.07) * cos((posOS.x - posOS.z) * (freq * 0.71) + t * 0.59);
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
                float uvOffset = 0.0;
                #ifdef _USE_CUSTOM_STREAMS
                dispMult = max(0.0, input.custom1.y);
                uvOffset = input.custom1.w;
                output.custom1 = input.custom1;
                #endif

                #ifdef _USE_VERTEX_DISP
                float procWave = ComputeSmokeBillow(posOS, _DispFreq, _DispSpeed);
                float2 dispUV = VFXScrollUV(TRANSFORM_TEX(input.uv, _DispTex), _DispScroll.xy) + float2(uvOffset * 0.5, uvOffset);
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

                float2 mainUV = TRANSFORM_TEX(input.uv, _MainTex) + float2(uvOffset * 0.37, uvOffset);
                output.uvRawMain = float4(input.uv, mainUV);
                output.eyeFog = float2(-posInputs.positionVS.z, ComputeFogFactor(posInputs.positionCS.z));

                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half coolAdd = (half)0.0;
                half heatBoost = (half)0.0;
                #ifdef _USE_CUSTOM_STREAMS
                coolAdd = (half)input.custom1.x;
                heatBoost = (half)input.custom1.z;
                #endif

                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));
                half3 normalWS = half3(SafeNormalize(float3(input.normalDisp.xyz)));
                normalWS = IS_FRONT_VFACE(frontFace, normalWS, -normalWS);
                half billboardAlphaMask = (half)1.0;
                half coreFacing = saturate(dot(normalWS, viewDirWS));

                #ifdef _USE_BILLBOARD_SPHERE_NORMAL
                // Synthesize smooth 3D volumetric sphere normal directly on standard Quad Billboards
                float2 sphereXY = input.uvRawMain.xy * 2.0 - 1.0;
                float r2 = dot(sphereXY, sphereXY);
                float radialDist = sqrt(r2);
                float sphereZ = sqrt(saturate(1.0 - r2));

                float3 camRightWS = SafeNormalize(UNITY_MATRIX_V[0].xyz);
                float3 camUpWS = SafeNormalize(UNITY_MATRIX_V[1].xyz);
                normalWS = half3(SafeNormalize(
                    camRightWS * sphereXY.x +
                    camUpWS * sphereXY.y +
                    float3(viewDirWS) * max(sphereZ, 0.05)
                ));
                coreFacing = saturate((half)sphereZ);
                billboardAlphaMask = (half)1.0 - smoothstep(_BillboardEdgeStart, (half)1.0, (half)radialDist);
                #endif

                // Dual-layer turbulent smoke noise (supports both grayscale seamless noise & straight-alpha cloud wash silhouettes)
                float2 uvLayer1 = VFXScrollUV(input.uvRawMain.zw, _MainScroll.xy);
                float2 uvLayer2 = VFXScrollUV(input.uvRawMain.zw * 1.63 + float2(0.41, 0.27), _SecondaryScroll.xy);
                half4 sample1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvLayer1);
                half4 sample2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvLayer2);
                half noise1 = sample1.r * sample1.a;
                half noise2 = sample2.r * sample2.a;
                #ifdef _USE_BILLBOARD_SPHERE_NORMAL
                half4 cloudSilhouette = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvRawMain.zw);
                half disp1 = SAMPLE_TEXTURE2D(_DispTex, sampler_DispTex, VFXScrollUV(input.uvRawMain.zw * 1.20, _MainScroll.xy)).r;
                half disp2 = SAMPLE_TEXTURE2D(_DispTex, sampler_DispTex, VFXScrollUV(input.uvRawMain.zw * 1.85 + float2(0.31, 0.47), _SecondaryScroll.xy)).r;
                half dispCombined = saturate(disp1 * (half)0.62 + disp2 * (half)0.38);
                billboardAlphaMask *= cloudSilhouette.a;
                half combinedNoise = saturate(dispCombined * (half)0.68 + cloudSilhouette.a * (half)0.32);
                #else
                half combinedNoise = saturate(noise1 * (half)0.62 + noise2 * (half)0.38);
                #endif
                half noiseVal = (combinedNoise > (half)1e-4) ? pow(combinedNoise, _NoiseContrast) : (half)0.0;

                // 1. Volumetric lit dark smoke shell with studio 3D fallback for zero-light Darkroom
                Light mainLight = GetMainLight();
                half3 safeLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(safeLightColor, half3(0.333, 0.333, 0.333));
                half hasMainLight = step((half)0.01, lightEnergy);

                half3 fallbackLightDirWS = normalize(half3(0.45, 0.78, -0.42));
                half3 mainLightDirWS = half3(SafeNormalize(mainLight.direction));
                half3 lightDirWS = normalize(lerp(fallbackLightDirWS, mainLightDirWS, hasMainLight));

                half halfLambert = dot(normalWS, lightDirWS) * (half)0.5 + (half)0.5;
                half billowFold = (combinedNoise - (half)0.5) * (half)2.0 * _NormalBillowPerturb
                                + input.normalDisp.w * (half)0.18;
                half smokeShade = saturate(halfLambert + billowFold);

                // Hemisphere sky/ground ambient fill + subtle forward/rim volumetric scatter
                half hemiFactor = normalWS.y * (half)0.5 + (half)0.5;
                half rimBase = saturate((half)1.0 - coreFacing);
                half rimScatter = ((rimBase > (half)1e-4) ? pow(rimBase, (half)2.2) : (half)0.0) * _SmokeRimScatter;
                half volumetricLight = saturate(smokeShade * (half)0.78 + hemiFactor * _SmokeAmbientStrength * (half)0.45 + rimScatter);

                half3 effectiveLightColor = lerp(half3(0.95, 0.92, 0.90), safeLightColor, hasMainLight);
                half3 lightTint = lerp(half3(1.0, 1.0, 1.0), effectiveLightColor, saturate(_MainLightTint));
                half3 smokeRGB = lerp(_SmokeShadowColor.rgb, _SmokeLitColor.rgb, volumetricLight) * lightTint;

                // 2. Core-Inside-Smoke physically inspired blackbody temperature cooling
                half coolProgress = saturate(_CoolProgress + coolAdd);
                half coreMask = (coreFacing > (half)1e-4) ? pow(coreFacing, max(_CorePower, (half)0.2)) : (half)0.0;
                half effectiveHeat = max((half)0.0, _HeatIntensity + heatBoost);

                // Shrink & cool incandescent core rapidly as coolProgress approaches 0.5 -> 1.0
                half heatEnvelope = saturate((half)1.0 - coolProgress);
                half temp = saturate(coreMask * noiseVal * heatEnvelope * effectiveHeat);

                // Smooth blackbody spectrum: Dark Smoke -> Blood-Red Ember -> Molten Lava Orange -> White-Hot Core
                half emberZone = smoothstep((half)0.06, (half)0.36, temp);
                half lavaZone = smoothstep((half)0.30, (half)0.68, temp);
                half whiteHotZone = smoothstep((half)0.64, (half)0.95, temp);

                half3 blackbodyRGB = lerp(_EmberColor.rgb, _LavaColor.rgb, lavaZone);
                blackbodyRGB = lerp(blackbodyRGB, _WhiteHotColor.rgb, whiteHotZone);

                // Internal fire glows through turbulent smoke crevices & softly warms surrounding soot
                half internalGlow = smoothstep((half)0.02, (half)0.42, temp) * heatEnvelope;
                smokeRGB += _EmberColor.rgb * (internalGlow * _InternalScatter * ((half)1.0 - emberZone * (half)0.5));

                half3 finalRGB = lerp(smokeRGB, blackbodyRGB, emberZone) * input.color.rgb;

                // 3. Soft volumetric smoke alpha & late-stage dissipation (zero hard cartoon outline)
                half lateCoolDissolve = smoothstep((half)0.58, (half)1.0, coolProgress) * _CoolToDissolveLink;
                half totalDissolve = saturate(_DissolveAmount + lateCoolDissolve);
                half safeSoft = max(_DissolveSoftness, (half)0.02);
                half smokeDissolveAlpha = smoothstep(
                    totalDissolve * ((half)1.0 + safeSoft) - safeSoft,
                    totalDissolve * ((half)1.0 + safeSoft),
                    saturate(combinedNoise * (half)0.78 + coreFacing * (half)0.32)
                );

                // Soften extreme grazing rim on 3D spheres so smoke puffs never show harsh polygonal edges
                half grazingSoft = lerp((half)1.0, smoothstep((half)0.0, (half)0.55, coreFacing), saturate(_EdgeSoftFade));
                half finalAlpha = smokeDissolveAlpha * billboardAlphaMask * grazingSoft * _SmokeOpacity * _SmokeLitColor.a * input.color.a;

                #ifdef _USE_SOFT_PARTICLES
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
