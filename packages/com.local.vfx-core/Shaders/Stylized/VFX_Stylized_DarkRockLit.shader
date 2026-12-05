Shader "VFXCore/Stylized Dark Rock Lit"
{
    Properties
    {
        [Header(Matte Basalt Rock Surface)]
        _RockBaseColor ("Rock Base Color (Charred Basalt)", Color) = (0.118, 0.106, 0.102, 1.0)
        _RockDarkColor ("Rock Crevice Shadow Color", Color) = (0.035, 0.031, 0.031, 1.0)
        _MainTex ("Rock Surface Noise Texture (FBM Cloud)", 2D) = "gray" {}
        _SurfaceNoiseStrength ("Surface Mottling Strength", Range(0.0, 1.0)) = 0.68
        _BumpStrength ("Micro Facet Relief Perturbation", Range(0.0, 1.0)) = 0.35

        [Header(Matte Lighting and Darkroom Studio Fallback)]
        _HalfLambertBlend ("Lambert To Half-Lambert Blend", Range(0.0, 1.0)) = 0.42
        _AmbientStrength ("Hemisphere Ambient Fill", Range(0.0, 1.0)) = 0.28
        _MainLightTint ("Main Light Color Influence", Range(0.0, 1.0)) = 0.45
        _StudioFallbackIntensity ("Darkroom Studio Fallback Light", Range(0.1, 1.5)) = 0.72
        _SpecIntensity ("Dry Matte Specular Intensity", Range(0.0, 0.35)) = 0.06
        _SpecPower ("Dry Matte Specular Tightness", Range(4.0, 64.0)) = 14.0

        [Header(Restrained Underside and Crevice Ember Glow)]
        [HDR] _EmberGlowColor ("Ember Crevice Glow Color (HDR)", Color) = (1.85, 0.24, 0.04, 1.0)
        _EmberAmount ("Ember Glow Amount", Range(0.0, 2.0)) = 0.32
        _EmberCreviceMask ("Crevice Restriction Weight", Range(0.0, 1.0)) = 0.78
        _EmberUndersideWeight ("Underside Bias Weight", Range(0.0, 1.0)) = 0.65
        _EmberCoolProgress ("Ember Cooling Progress", Range(0.0, 1.0)) = 0.0
        _EmberCoolSpeed ("Ember Rapid Cooldown Exponent", Range(0.5, 6.0)) = 2.2

        [Header(Blast Backlight Rim Glow)]
        [HDR] _BlastRimColor ("Blast Backlight Rim Color", Color) = (1.0, 0.45, 0.08, 1.0)
        _BlastRimIntensity ("Blast Backlight Rim Intensity", Range(0.0, 8.0)) = 0.0
        _BlastRimPower ("Blast Backlight Rim Power", Range(1.0, 6.0)) = 2.4
        _BlastRimLifeFade ("Blast Rim Fade With Particle Alpha", Range(0.0, 1.0)) = 1.0
        _BlastCenterWS ("Blast Center World Position", Vector) = (0.0, 0.72, 0.0, 0.0)
        _BlastRimDirectional ("Blast Facing Directional Weight", Range(0.0, 1.0)) = 0.0
        _BlastRimFalloffStart ("Blast Rim Falloff Start Distance", Range(0.1, 8.0)) = 1.2
        _BlastRimFalloffEnd ("Blast Rim Falloff End Distance", Range(0.5, 16.0)) = 4.0

        [Header(Particle Custom Streams TEXCOORD1)]
        [Toggle(_USE_CUSTOM_STREAMS)] _UseCustomStreams ("Use Custom1 (x:EmberCool y:EmberMult z:CharDarken w:UVOffset)", Float) = 0

        [Header(Render States)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (2=Back Recommended)", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Transparent-40"
            "IgnoreProjector" = "True"
            "PreviewType" = "Sphere"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma shader_feature_local _USE_CUSTOM_STREAMS

            #include "../VFXCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _RockBaseColor;
                half4 _RockDarkColor;
                float4 _MainTex_ST;
                half _SurfaceNoiseStrength;
                half _BumpStrength;

                half _HalfLambertBlend;
                half _AmbientStrength;
                half _MainLightTint;
                half _StudioFallbackIntensity;
                half _SpecIntensity;
                half _SpecPower;

                half4 _EmberGlowColor;
                half _EmberAmount;
                half _EmberCreviceMask;
                half _EmberUndersideWeight;
                half _EmberCoolProgress;
                half _EmberCoolSpeed;

                half4 _BlastRimColor;
                half _BlastRimIntensity;
                half _BlastRimPower;
                half _BlastRimLifeFade;
                float4 _BlastCenterWS;
                half _BlastRimDirectional;
                float _BlastRimFalloffStart;
                float _BlastRimFalloffEnd;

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
                float2 uvMain     : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                float fogFactor   : TEXCOORD3;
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

                output.uvMain = TRANSFORM_TEX(input.uv, _MainTex) + float2(uvOffset, uvOffset * 0.73);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);

                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half coolAdd = (half)0.0;
                half emberMult = (half)1.0;
                half charDarken = (half)0.0;
                #ifdef _USE_CUSTOM_STREAMS
                coolAdd = saturate((half)input.custom1.x);
                emberMult = max((half)0.0, (half)input.custom1.y);
                charDarken = saturate((half)input.custom1.z);
                #endif

                half3 geomNormalWS = half3(SafeNormalize(float3(input.normalWS)));
                geomNormalWS = IS_FRONT_VFACE(frontFace, geomNormalWS, -geomNormalWS);
                half3 viewDirWS = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));

                // Dual-scale rock FBM noise for rough volcanic mottling & micro-crevice shading
                half noisePrimary = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvMain).r;
                half noiseDetail = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uvMain * 2.37 + float2(0.31, 0.59)).r;
                half rockHeight = saturate(noisePrimary * (half)0.68 + noiseDetail * (half)0.32);

                // Screen-space micro-facet relief perturbation (adds crisp basalt grain without needing tangent normal maps)
                float3 dPosX = ddx(input.positionWS);
                float3 dPosY = ddy(input.positionWS);
                float dHeightX = ddx((float)rockHeight);
                float dHeightY = ddy((float)rockHeight);
                float3 r1 = cross(dPosY, float3(geomNormalWS));
                float3 r2 = cross(float3(geomNormalWS), dPosX);
                float detSign = (dot(dPosX, r1) < 0.0) ? -1.0 : 1.0;
                float3 surfGrad = detSign * (r1 * dHeightX + r2 * dHeightY);
                float pixelSpan = max(sqrt(length(dPosX) * length(dPosY)), 1e-4);
                float3 clampedGrad = clamp(surfGrad / pixelSpan, float3(-1.5, -1.5, -1.5), float3(1.5, 1.5, 1.5));
                half3 shadedNormalWS = half3(SafeNormalize(float3(geomNormalWS) - clampedGrad * ((float)_BumpStrength * 0.45)));

                // Base basalt albedo with crevice darkening & optional vertex color tint
                half mottleMask = lerp((half)0.5, rockHeight, saturate(_SurfaceNoiseStrength));
                half3 rockAlbedo = lerp(_RockDarkColor.rgb, _RockBaseColor.rgb, mottleMask);
                rockAlbedo *= lerp(half3(1.0, 1.0, 1.0), input.color.rgb, (half)0.65);
                rockAlbedo *= ((half)1.0 - charDarken * (half)0.45);

                // Main light Lambert / Half-Lambert + Darkroom studio 3D fallback light
                Light mainLight = GetMainLight();
                half3 safeLightColor = max(half3(mainLight.color), half3(0.0, 0.0, 0.0));
                half lightEnergy = dot(safeLightColor, half3(0.333, 0.333, 0.333));
                half hasMainLight = step((half)0.01, lightEnergy);

                half3 fallbackLightDirWS = normalize(half3(0.45, 0.78, -0.42));
                half3 mainLightDirWS = half3(SafeNormalize(mainLight.direction));
                half3 lightDirWS = normalize(lerp(fallbackLightDirWS, mainLightDirWS, hasMainLight));

                half rawNdotL = dot(shadedNormalWS, lightDirWS);
                half lambert = saturate(rawNdotL);
                half halfLambert = saturate(rawNdotL * (half)0.5 + (half)0.5);
                half diffuseTerm = lerp(lambert, halfLambert, saturate(_HalfLambertBlend));

                // Hemisphere ambient fill (cool stone top / deep soot bounce) prevents pitch-black silhouette collapse
                half hemiUp = shadedNormalWS.y * (half)0.5 + (half)0.5;
                half3 hemiAmbient = lerp(half3(0.10, 0.09, 0.09), half3(0.28, 0.30, 0.34), hemiUp) * _AmbientStrength;

                half3 fallbackLightColor = half3(0.92, 0.90, 0.88) * _StudioFallbackIntensity;
                half3 effectiveLightColor = lerp(fallbackLightColor, safeLightColor, hasMainLight);
                half3 lightResponse = lerp(half3(1.0, 1.0, 1.0), effectiveLightColor, saturate(_MainLightTint));

                // Subtle cavity AO from rock noise keeps fissures genuinely dark and heavy
                half creviceAO = lerp((half)0.45, (half)1.0, rockHeight);
                half3 diffuseRGB = rockAlbedo * (diffuseTerm * lightResponse + hemiAmbient) * creviceAO;

                // Very restrained matte rough stone specular on exposed ridges only
                half3 halfVecWS = normalize(lightDirWS + viewDirWS);
                half ndoth = saturate(dot(shadedNormalWS, halfVecWS));
                half specTerm = (ndoth > (half)1e-4) ? pow(max(ndoth, (half)1e-5), max(_SpecPower, (half)2.0)) : (half)0.0;
                half3 specRGB = lightResponse * (specTerm * _SpecIntensity * rockHeight * lambert);

                // Restrained underside + deep crevice dark-red ember glow (rapidly cools via Custom1.x during debris flight)
                half creviceMask = smoothstep((half)0.48, (half)0.12, rockHeight);
                half undersideMask = smoothstep((half)0.05, (half)0.78, saturate(-geomNormalWS.y));
                half emberSpatialMask = lerp((half)1.0, creviceMask, saturate(_EmberCreviceMask))
                                      * lerp((half)1.0, undersideMask, saturate(_EmberUndersideWeight));

                half coolRemaining = saturate((half)1.0 - saturate(_EmberCoolProgress + coolAdd));
                half emberCooldown = (coolRemaining > (half)1e-4) ? pow(max(coolRemaining, (half)1e-5), max(_EmberCoolSpeed, (half)0.25)) : (half)0.0;
                half3 emberRGB = _EmberGlowColor.rgb * (emberSpatialMask * emberCooldown * _EmberAmount * emberMult);

                // Fresnel blast backlight rim glow: searing orange-gold edge catch on debris silhouettes in front of fire core
                half rimBase = (half)1.0 - saturate(dot(shadedNormalWS, viewDirWS));
                half rim = (rimBase > (half)1e-5) ? pow(max(rimBase, (half)1e-5), max(_BlastRimPower, (half)0.25)) : (half)0.0;
                half blastLifeFactor = saturate(input.color.a) * emberCooldown;
                half blastFadeMult = lerp((half)1.0, blastLifeFactor, saturate(_BlastRimLifeFade));
                half blastDirFactor = (half)1.0;
                if (_BlastRimDirectional > (half)0.001)
                {
                    float3 toBlastVec = _BlastCenterWS.xyz - input.positionWS;
                    float distToBlast = length(toBlastVec);
                    float3 toBlastDir = toBlastVec / max(distToBlast, 1e-4);
                    half facingMask = saturate(dot(shadedNormalWS, (half3)toBlastDir) * (half)0.65 + (half)0.35);
                    half radialAtten = (half)1.0 - (half)smoothstep(_BlastRimFalloffStart, max(_BlastRimFalloffEnd, _BlastRimFalloffStart + 0.05), distToBlast);
                    blastDirFactor = lerp((half)1.0, facingMask * radialAtten, saturate(_BlastRimDirectional));
                }
                half3 blastRimRGB = _BlastRimColor.rgb * (rim * _BlastRimIntensity * blastFadeMult * blastDirFactor);

                half3 finalRGB = diffuseRGB + specRGB + emberRGB + blastRimRGB;
                finalRGB = MixFog(finalRGB, input.fogFactor);

                return half4(finalRGB, (half)1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
