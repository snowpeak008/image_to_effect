Shader "VFXForge/URP17/ArchetypeMeshErosion"
{
    Properties
    {
        [Header(Textures And UV)]
        _MainTex ("Main Mask / Flow Texture", 2D) = "white" {}
        _NoiseTex ("Erosion Noise Texture", 2D) = "gray" {}
        _DistortTex ("Domain Warp Noise", 2D) = "gray" {}
        _UsePolarUV ("Use Polar Coordinates (0=Cartesian, 1=Polar)", Range(0, 1)) = 0.0
        _PolarCenter ("Polar Center UV", Vector) = (0.5, 0.5, 0, 0)
        _UVTilingOffset ("Main UV Tiling (XY) Offset (ZW)", Vector) = (1, 1, 0, 0)
        _MainScroll ("Main UV Scroll Speed (XY) Accent G-Scroll (ZW)", Vector) = (0, 0, 0, 0)
        _FlowScrollSpeed ("Runtime Flow Scroll Additive (XY)", Vector) = (0, 0, 0, 0)
        _NoiseScroll ("Noise Tiling (XY) Scroll Speed (ZW)", Vector) = (2, 2, 0.6, -0.4)
        _NoiseTilingScale ("Runtime Noise Tiling Scale", Range(0.2, 8.0)) = 1.0
        _DistortScroll ("Warp Tiling (XY) Scroll Speed (ZW)", Vector) = (1.5, 1.5, -0.35, 0.5)

        [Header(Archetype Modes)]
        _UseSlashRGBA ("Use Slash RGBA Channels (R=Core G=Wake B=Noise A=Mask)", Range(0, 1)) = 0.0
        _UseMainAlphaOnly ("Use MainTex RGBA Direct (0=R*A, 1=PrimaryRGBA, 2=SecondaryRGBA)", Range(0, 2)) = 0.0
        _PillarBeamMode ("Multi-Channel Swirl/Beam Mode (0=Off, 1=R-Body+G-Accent*A)", Range(0, 1)) = 0.0
        _StatusDissolveMode ("Status Dissolve Channel (0=Off, 1=R-Burn, 2=G-Frost, 3=B-Shock, 4=CycleRGB)", Range(0, 4)) = 0.0
        _SweepHead ("Directional Sweep Head U (0-1.2)", Range(0, 1.3)) = 1.2
        _SweepTail ("Directional Sweep Tail U (-0.2-1.2)", Range(-0.2, 1.2)) = -0.2
        _SweepSoftness ("Sweep Edge Softness", Range(0.01, 0.5)) = 0.14
        _VerticalReveal ("Vertical Reveal Progress (0=Hidden, 1=Full)", Range(0, 1.2)) = 1.2
        _RevealSoftness ("Vertical Reveal Softness", Range(0.02, 0.4)) = 0.12

        [Header(Deterministic Timing)]
        _UseManualTime ("Use Deterministic Manual Time", Range(0, 1)) = 1.0
        _VfxTime ("Manual VFX Time (Seconds)", Float) = 0.0

        [Header(Color HDR And Grading)]
        [HDR] _PrimaryColor ("Primary HDR Color", Color) = (2.8, 0.85, 0.25, 1)
        [HDR] _SecondaryColor ("Secondary Rim / Edge HDR Color", Color) = (0.9, 0.2, 0.08, 1)
        [HDR] _CoreHotColor ("Core White-Hot Tint", Color) = (3.5, 2.8, 2.2, 1)
        _EmissionGain ("Runtime Emission Gain", Range(0, 8)) = 1.0
        _Opacity ("Global Opacity", Range(0, 2)) = 1.0
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0

        [Header(Domain Warp And Erosion)]
        _WarpStrength ("Domain Warp Strength", Range(0, 0.5)) = 0.08
        _ErosionProgress ("Erosion Dissolve (0=Full, 1=Gone)", Range(0, 1)) = 0.12
        _ErosionSoftness ("Erosion Edge Softness", Range(0.01, 0.8)) = 0.18
        _EdgeGlowWidth ("Erosion Edge Glow Width", Range(0, 0.4)) = 0.12

        [Header(Fresnel And Depth Intersection)]
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 2.2
        _FresnelIntensity ("Fresnel Intensity", Range(0, 4.0)) = 1.2
        _FresnelUnmasked ("Apply Fresnel/Intersection Outside Mask (1=Shield Dome, 0=Masked Card)", Range(0, 1)) = 0.0
        _IntersectionDepth ("Depth Intersection Distance", Range(0.01, 3.0)) = 0.45
        _IntersectionIntensity ("Depth Intersection Boost", Range(0, 4.0)) = 1.0

        [Header(Blend State)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VFXForgeArchetypeMeshForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                float  localY     : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_MainTex);    SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);   SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_DistortTex); SAMPLER(sampler_DistortTex);

            CBUFFER_START(UnityPerMaterial)
                float _UsePolarUV;
                float4 _PolarCenter;
                float4 _UVTilingOffset;
                float4 _MainScroll;
                float4 _FlowScrollSpeed;
                float4 _NoiseScroll;
                float _NoiseTilingScale;
                float4 _DistortScroll;

                float _UseSlashRGBA;
                float _UseMainAlphaOnly;
                float _PillarBeamMode;
                float _StatusDissolveMode;
                float _SweepHead;
                float _SweepTail;
                float _SweepSoftness;
                float _VerticalReveal;
                float _RevealSoftness;

                float _UseManualTime;
                float _VfxTime;

                float4 _PrimaryColor;
                float4 _SecondaryColor;
                float4 _CoreHotColor;
                float _EmissionGain;
                float _Opacity;
                float _HueShiftDegrees;
                float _SaturationScale;
                float _ContrastGamma;

                float _WarpStrength;
                float _ErosionProgress;
                float _ErosionSoftness;
                float _EdgeGlowWidth;

                float _FresnelPower;
                float _FresnelIntensity;
                float _FresnelUnmasked;
                float _IntersectionDepth;
                float _IntersectionIntensity;
            CBUFFER_END

            float3 ApplyVfxColorGrading(float3 col, float hueDeg, float satScale, float contrastGamma)
            {
                float3 safeCol = max(col, 0.0);
                if (abs(hueDeg) > 0.01)
                {
                    float rad = hueDeg * (3.14159265 / 180.0);
                    float cosA = cos(rad);
                    float sinA = sin(rad);
                    float3 k = float3(0.57735027, 0.57735027, 0.57735027);
                    safeCol = safeCol * cosA + cross(k, safeCol) * sinA + k * dot(k, safeCol) * (1.0 - cosA);
                    safeCol = max(safeCol, 0.0);
                }
                float luma = dot(safeCol, float3(0.2126, 0.7152, 0.0722));
                safeCol = max(lerp(luma.xxx, safeCol, max(0.0, satScale)), 0.0);
                if (abs(contrastGamma - 1.0) > 0.001)
                {
                    safeCol = pow(max(safeCol, 1e-5), max(0.3, contrastGamma));
                }
                return safeCol;
            }

            float2 ToPolar(float2 uv, float2 center)
            {
                float2 delta = uv - center;
                float radius = length(delta) * 2.0;
                float angle = atan2(delta.y, delta.x) * (1.0 / (2.0 * PI)) + 0.5;
                return float2(angle, radius);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                output.screenPos = ComputeScreenPos(posInputs.positionCS);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.localY = input.positionOS.y;
                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Strictly deterministic timeline driven by _VfxTime (zero engine clock jitter)
                float t = _VfxTime * max(_UseManualTime, 1.0);
                float2 flowVel = _MainScroll.xy + _FlowScrollSpeed.xy;

                float2 baseUV = lerp(input.uv, ToPolar(input.uv, _PolarCenter.xy), _UsePolarUV);
                float2 mainUV = baseUV * _UVTilingOffset.xy + _UVTilingOffset.zw + flowVel * t;

                // Domain Warp UV offset
                float2 warpUV = baseUV * (_DistortScroll.xy * _NoiseTilingScale) + _DistortScroll.zw * t;
                float2 warpSample = SAMPLE_TEXTURE2D(_DistortTex, sampler_DistortTex, warpUV).rg * 2.0 - 1.0;
                float2 warpedMainUV = mainUV + warpSample * _WarpStrength;
                float2 noiseUV = baseUV * (_NoiseScroll.xy * _NoiseTilingScale) + _NoiseScroll.zw * t + warpSample * (_WarpStrength * 0.75);

                float4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedMainUV);
                float noiseVal = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r;

                // Directional sweep window along U
                float sweepSoft = max(0.01, _SweepSoftness);
                float headMask = 1.0 - smoothstep(_SweepHead - sweepSoft, _SweepHead + sweepSoft, input.uv.x);
                float tailNoise = (noiseVal - 0.5) * 0.25;
                float tailMask = smoothstep(_SweepTail - sweepSoft, _SweepTail + sweepSoft, input.uv.x + tailNoise);
                float sweepMask = saturate(headMask * tailMask);

                // Vertical reveal
                float revSoft = max(0.02, _RevealSoftness);
                float verticalMask = 1.0 - smoothstep(_VerticalReveal - revSoft, _VerticalReveal + revSoft, input.localY);
                float revealBand = smoothstep(_VerticalReveal - revSoft * 1.5, _VerticalReveal, input.localY) * verticalMask;

                float maskField = 0.0;
                float3 coreColor = float3(0.0, 0.0, 0.0);
                float erosionAlpha = 0.0;
                float edgeBand = 0.0;

                if (_UseSlashRGBA > 0.5)
                {
                    float bladeCore = mainSample.r;
                    float wake = mainSample.g;
                    float slashNoise = lerp(mainSample.b, noiseVal, 0.45);
                    float shape = mainSample.a * sweepMask;

                    maskField = saturate((bladeCore * 1.25 + wake * 0.85) * shape * lerp(0.55, 1.15, slashNoise));
                    float cutMin = _ErosionProgress;
                    float cutMax = _ErosionProgress + max(0.01, _ErosionSoftness);
                    erosionAlpha = smoothstep(cutMin, cutMax, maskField) * shape;
                    edgeBand = saturate((smoothstep(cutMin, cutMin + max(0.01, _EdgeGlowWidth), maskField) - smoothstep(cutMin, cutMax, maskField)) * 2.5);

                    float3 outerCol = _SecondaryColor.rgb * 0.55;
                    float3 midCol = lerp(outerCol, _PrimaryColor.rgb, saturate(wake * 1.3 + bladeCore * 0.5));
                    coreColor = lerp(midCol, _CoreHotColor.rgb, saturate(pow(max(0.0, bladeCore), 1.6) * 1.35));
                }
                else if (_StatusDissolveMode > 0.5)
                {
                    float chVal = mainSample.g;
                    float3 statusPrimary = _PrimaryColor.rgb;
                    float3 statusEdge = _CoreHotColor.rgb;
                    if (_StatusDissolveMode < 1.5)
                    {
                        chVal = mainSample.r;
                    }
                    else if (_StatusDissolveMode < 2.5)
                    {
                        chVal = mainSample.g;
                    }
                    else if (_StatusDissolveMode < 3.5)
                    {
                        chVal = mainSample.b;
                    }
                    else
                    {
                        float wFrost = 1.0 - smoothstep(0.75, 1.02, t);
                        float wShock = smoothstep(1.62, 1.88, t);
                        float wBurn = saturate(1.0 - wFrost - wShock);
                        chVal = mainSample.g * wFrost + mainSample.r * wBurn + mainSample.b * wShock;
                        float3 frostCol = float3(0.20, 1.25, 2.35);
                        float3 burnCol  = float3(2.25, 0.52, 0.06);
                        float3 shockCol = float3(0.72, 0.32, 2.45);
                        statusPrimary = frostCol * wFrost + burnCol * wBurn + shockCol * wShock;
                        statusEdge = lerp(statusPrimary * 1.45, float3(2.6, 2.3, 1.9), 0.32);
                    }

                    float crackLine = smoothstep(0.38, 0.76, chVal);
                    maskField = saturate((chVal * 0.80 + noiseVal * 0.24) * sweepMask * verticalMask);
                    float cutMin = _ErosionProgress;
                    float cutMax = _ErosionProgress + max(0.015, _ErosionSoftness);
                    erosionAlpha = smoothstep(cutMin, cutMax, maskField);
                    edgeBand = saturate((smoothstep(cutMin - max(0.015, _EdgeGlowWidth), cutMin, maskField) - erosionAlpha) * 2.4);
                    coreColor = lerp(statusPrimary * 0.25, statusPrimary, saturate(crackLine * 0.90 + 0.12));
                    coreColor = lerp(coreColor, statusEdge, saturate(edgeBand * 0.90 + pow(crackLine, 2.4) * 0.45));
                }
                else if (_PillarBeamMode > 0.5)
                {
                    float2 accentUV = baseUV * _UVTilingOffset.xy + _UVTilingOffset.zw + (_MainScroll.zw + _FlowScrollSpeed.xy) * t + warpSample * (_WarpStrength * 0.6);
                    float accentG = (dot(_MainScroll.zw + _FlowScrollSpeed.xy, _MainScroll.zw + _FlowScrollSpeed.xy) > 0.0001)
                        ? SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, accentUV).g
                        : mainSample.g;
                    float uvFeather = smoothstep(0.0, 0.14, input.uv.y) * (1.0 - smoothstep(0.58, 0.97, input.uv.y));
                    float bodyEnergy = saturate(mainSample.r * 1.05 + accentG * 0.85) * uvFeather;
                    float packNoise = lerp(mainSample.b, noiseVal, 0.50);
                    maskField = bodyEnergy * lerp(0.45, 1.15, packNoise) * sweepMask * verticalMask;
                    float cutMin = _ErosionProgress;
                    float cutMax = _ErosionProgress + max(0.015, _ErosionSoftness);
                    erosionAlpha = smoothstep(cutMin, cutMax, maskField) * uvFeather;
                    edgeBand = saturate((smoothstep(cutMin, cutMin + max(0.015, _EdgeGlowWidth), maskField) - smoothstep(cutMin, cutMax, maskField)) * 1.8) * uvFeather;
                    float3 bodyCol = lerp(_SecondaryColor.rgb, _PrimaryColor.rgb, saturate(mainSample.r * 1.15));
                    coreColor = lerp(bodyCol, _CoreHotColor.rgb, saturate(accentG * 1.25));
                }
                else
                {
                    float useDirect = step(0.5, _UseMainAlphaOnly);
                    float mainEnergy = lerp(mainSample.r * mainSample.a, max(mainSample.a, dot(mainSample.rgb, float3(0.33, 0.34, 0.33)) * mainSample.a), useDirect);
                    maskField = mainEnergy * lerp(0.60, 1.05, noiseVal) * sweepMask * verticalMask;
                    float cutMin = _ErosionProgress;
                    float cutMax = _ErosionProgress + max(0.01, _ErosionSoftness);
                    erosionAlpha = smoothstep(cutMin, cutMax, maskField);
                    edgeBand = saturate((smoothstep(cutMin, cutMin + max(0.01, _EdgeGlowWidth), maskField) - erosionAlpha) * 2.0);
                    float3 primaryChoice = (_UseMainAlphaOnly > 1.5) ? _SecondaryColor.rgb : _PrimaryColor.rgb;
                    float3 secondaryChoice = (_UseMainAlphaOnly > 1.5) ? _CoreHotColor.rgb * 0.65 : _SecondaryColor.rgb;
                    coreColor = lerp(secondaryChoice, primaryChoice, saturate(maskField + 0.25));
                }

                // Fresnel rim (cross-API DX11/DX12/Vulkan/Metal front-face handling)
                half faceSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                float3 nWS = normalize(input.normalWS) * faceSign;
                float3 vWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float fresnel = pow(1.0 - saturate(dot(nWS, vWS)), max(0.5, _FresnelPower)) * _FresnelIntensity * verticalMask;

                // Depth intersection glow
                float intersectionGlow = 0.0;
                if (_IntersectionIntensity > 0.001)
                {
                    float2 screenUV = input.screenPos.xy / max(0.0001, input.screenPos.w);
                    float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    float meshDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                    float diff = max(0.0, sceneDepth - meshDepth);
                    intersectionGlow = (1.0 - saturate(diff / max(0.01, _IntersectionDepth))) * _IntersectionIntensity * verticalMask;
                }

                float rimMask = lerp(saturate(mainSample.r * mainSample.a * sweepMask * verticalMask), verticalMask * (1.0 - _ErosionProgress), _FresnelUnmasked);
                if (_PillarBeamMode > 0.5)
                {
                    float uvRimFade = smoothstep(0.0, 0.14, input.uv.y) * (1.0 - smoothstep(0.58, 0.97, input.uv.y));
                    rimMask *= uvRimFade;
                }
                float3 finalColor = (coreColor * (1.0 + edgeBand * 1.2 + revealBand * 1.6) + _SecondaryColor.rgb * ((fresnel + intersectionGlow) * rimMask)) * _EmissionGain;
                finalColor *= input.color.rgb;
                finalColor = ApplyVfxColorGrading(finalColor, _HueShiftDegrees, _SaturationScale, _ContrastGamma);
                finalColor = MixFog(finalColor, input.fogFactor);

                float finalAlpha = saturate((erosionAlpha + saturate((fresnel * 0.40 + intersectionGlow * 0.55 + revealBand * 0.5) * rimMask)) * _Opacity * input.color.a);
                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Particles/Unlit"
}
