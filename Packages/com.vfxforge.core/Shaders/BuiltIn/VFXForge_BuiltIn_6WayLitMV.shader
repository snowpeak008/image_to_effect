Shader "VFXForge/BuiltIn/6WayLitMV"
{
    Properties
    {
        [Header(Six Way Maps Linear)]
        _RLTMap ("RLT Map (R:+X G:-X B:+Y A:OptionalAlpha)", 2D) = "white" {}
        _BBFMap ("BBF Map (R:-Y G:+Z B:-Z A:Ambient)", 2D) = "gray" {}
        _FireAlphaMap ("Fire+Alpha Map (sRGB Fire, Linear Alpha)", 2D) = "white" {}
        _UseFireAlphaMap ("Use Separate FireAlphaMap (0=RLT.a, 1=FireAlpha)", Range(0, 1)) = 0.0
        _MVMap ("Motion Vector Map (RG)", 2D) = "bump" {}
        _TempMap ("Temperature / Fire Core Map (R)", 2D) = "black" {}
        _TempRamp ("Temperature Color Ramp LUT", 2D) = "white" {}

        [Header(Flipbook And Optical Flow)]
        _FlipbookGrid ("Flipbook Cols (X) Rows (Y)", Vector) = (8, 8, 0, 0)
        _FrameProgress ("Manual Frame Progress (0-1)", Range(0, 1)) = 0.0
        _UseParticleAge ("Use Custom UV2.x Progress (0=Manual, 1=Particle)", Range(0, 1)) = 0.0
        _MotionVectorStrength ("Motion Vector Blend Strength", Range(0, 0.25)) = 0.04
        _FlipMotionVectorY ("Flip Motion Vector Y", Range(-1, 1)) = 1.0
        _UseManualTime ("Use Manual Deterministic Time", Range(0, 1)) = 1.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _FlowScrollSpeed ("UV Flow Scroll Speed (XY)", Vector) = (0.0, 0.45, 0.0, 0.0)
        _NoiseTilingScale ("Noise Tiling Scale", Range(0.2, 8.0)) = 1.0

        [Header(Smoke Lighting And Style)]
        _SmokeAlbedo ("Smoke Albedo Tint", Color) = (0.36, 0.34, 0.35, 1)
        _ShadowTint ("Smoke Shadow Tint", Color) = (0.05, 0.05, 0.06, 1)
        _AmbientStrength ("Ambient GI Strength", Range(0, 2)) = 0.55
        _LightingResponse ("Directional Lighting Response", Range(0, 3)) = 1.25
        _InternalScatter ("Internal Fire-to-Smoke Scatter", Range(0, 2)) = 0.45
        _AlphaScale ("Opacity Scale", Range(0, 3)) = 1.15
        _AlphaErosion ("Alpha Erosion", Range(0, 1)) = 0.0
        _ErosionSoftness ("Erosion Softness", Range(0.01, 0.8)) = 0.18
        _FresnelPower ("Rim Fresnel Power", Range(0.5, 8.0)) = 2.2

        [Header(Blackbody Fire Emission And Color Grading)]
        [HDR] _EmissionColor ("Emission HDR Tint", Color) = (1.6, 0.85, 0.35, 1)
        _EmissionIntensity ("Emission Intensity", Range(0, 16)) = 1.6
        _FireDecay ("Dynamic Fire Decay Multiplier", Range(0, 2)) = 1.0
        _TempThreshold ("Temperature Threshold", Range(0, 1)) = 0.08
        _TempGamma ("Temperature Contrast Gamma", Range(0.25, 4.0)) = 1.35
        _UseTempRamp ("Use TempRamp LUT (0=NativeBlackbody, 1=LUT)", Range(0, 1)) = 0.0
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0

        [Header(Soft Particles)]
        _SoftParticleFade ("Soft Particle Fade Distance", Range(0.01, 5.0)) = 0.45
        _EnableSoftParticles ("Enable Soft Particles", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VFXForgeBuiltIn6WayForward"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex  : POSITION;
                float3 normal  : NORMAL;
                float4 tangent : TANGENT;
                float4 color   : COLOR;
                float4 uv0     : TEXCOORD0;
                float4 uv1     : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos         : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 color       : COLOR;
                float3 worldPos    : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 worldTan    : TEXCOORD3;
                float3 worldBitan  : TEXCOORD4;
                float4 screenPos   : TEXCOORD5;
                float  progress    : TEXCOORD6;
                UNITY_FOG_COORDS(7)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            sampler2D _RLTMap;
            sampler2D _BBFMap;
            sampler2D _FireAlphaMap;
            sampler2D _MVMap;
            sampler2D _TempMap;
            sampler2D _TempRamp;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _FlipbookGrid;
            float _FrameProgress;
            float _UseParticleAge;
            float _MotionVectorStrength;
            float _FlipMotionVectorY;
            float _UseFireAlphaMap;
            float _UseManualTime;
            float _VfxTime;
            float4 _FlowScrollSpeed;
            float _NoiseTilingScale;

            float4 _SmokeAlbedo;
            float4 _ShadowTint;
            float _AmbientStrength;
            float _LightingResponse;
            float _InternalScatter;
            float _AlphaScale;
            float _AlphaErosion;
            float _ErosionSoftness;
            float _FresnelPower;

            float4 _EmissionColor;
            float _EmissionIntensity;
            float _FireDecay;
            float _TempThreshold;
            float _TempGamma;
            float _UseTempRamp;
            float _HueShiftDegrees;
            float _SaturationScale;
            float _ContrastGamma;

            float _SoftParticleFade;
            float _EnableSoftParticles;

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

            float2 ComputeFlipbookUV(float2 uv, float frameIndex, float2 grid)
            {
                float totalFrames = max(1.0, grid.x * grid.y);
                float idx = fmod(max(0.0, floor(frameIndex)), totalFrames);
                float col = fmod(idx, grid.x);
                float row = floor(idx / grid.x);
                float flippedRow = (grid.y - 1.0) - row;
                return (uv + float2(col, flippedRow)) / grid;
            }

            float Eval6WayLight(float3 lightDirWS, float3 tangentWS, float3 bitangentWS, float3 normalWS, float3 rlt, float3 bbf)
            {
                float3x3 tbn = float3x3(tangentWS, bitangentWS, normalWS);
                float3 lTS = normalize(mul(tbn, lightDirWS));

                float lx = (lTS.x >= 0.0) ? rlt.r : rlt.g;
                float ly = (lTS.y >= 0.0) ? rlt.b : bbf.r;
                float lz = (lTS.z >= 0.0) ? bbf.b : bbf.g;

                float3 w = abs(lTS);
                float wSum = max(0.0001, w.x + w.y + w.z);
                return (lx * w.x + ly * w.y + lz * w.z) / wSum;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldTan = UnityObjectToWorldDir(v.tangent.xyz);
                o.worldBitan = cross(o.worldNormal, o.worldTan) * v.tangent.w;
                o.uv = v.uv0.xy;
                o.color = v.color;
                o.screenPos = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screenPos.z);
                o.progress = lerp(_FrameProgress, v.uv1.x, _UseParticleAge);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float detTime = _VfxTime * step(0.5, _UseManualTime);
                float2 grid = max(float2(1.0, 1.0), _FlipbookGrid.xy);
                float totalFrames = max(1.0, grid.x * grid.y);
                float frameFloat = clamp(i.progress, 0.0, 0.9999) * (totalFrames - 1.0);
                float frameA = floor(frameFloat);
                float frameB = min(totalFrames - 1.0, frameA + 1.0);
                float blend = frac(frameFloat);

                float2 uvA = ComputeFlipbookUV(i.uv, frameA, grid);
                float2 uvB = ComputeFlipbookUV(i.uv, frameB, grid);

                float2 mvA = (tex2D(_MVMap, uvA).rg * 2.0 - 1.0) * float2(1.0, _FlipMotionVectorY);
                float2 mvB = (tex2D(_MVMap, uvB).rg * 2.0 - 1.0) * float2(1.0, _FlipMotionVectorY);

                float2 cellScale = 1.0 / grid;
                float2 flowDrift = sin((i.uv * _NoiseTilingScale + _FlowScrollSpeed.xy * detTime) * 6.2831853) * (0.0025 * _MotionVectorStrength) * cellScale;
                float2 warpedUvA = uvA - mvA * (blend * _MotionVectorStrength) * cellScale + flowDrift;
                float2 warpedUvB = uvB + mvB * ((1.0 - blend) * _MotionVectorStrength) * cellScale + flowDrift;

                float4 rlt = lerp(tex2D(_RLTMap, warpedUvA), tex2D(_RLTMap, warpedUvB), blend);
                float4 bbf = lerp(tex2D(_BBFMap, warpedUvA), tex2D(_BBFMap, warpedUvB), blend);
                float4 fireAlpha = lerp(tex2D(_FireAlphaMap, warpedUvA), tex2D(_FireAlphaMap, warpedUvB), blend);
                float tempVal = lerp(tex2D(_TempMap, warpedUvA).r, tex2D(_TempMap, warpedUvB).r, blend);

                // Built-in RP 6-Way lighting using directional main light + ShadeSH9 ambient GI
                float3 nWS = normalize(i.worldNormal);
                float3 tWS = normalize(i.worldTan);
                float3 bWS = normalize(i.worldBitan);

                float3 mainLightDir = normalize(_WorldSpaceLightPos0.xyz);
                float3 mainLightCol = _LightColor0.rgb;
                float main6Way = Eval6WayLight(mainLightDir, tWS, bWS, nWS, rlt.rgb, bbf.rgb);
                float3 directLight = mainLightCol * (main6Way * _LightingResponse);

                float cavityAO = saturate(dot(rlt.rgb, float3(0.33, 0.33, 0.34)) * 0.65 + bbf.b * 0.35);
                float3 ambientGI = (ShadeSH9(float4(nWS, 1.0)) + 0.08) * _AmbientStrength * lerp(0.45, 1.0, cavityAO);
                float lightShade = smoothstep(0.04, 0.88, main6Way);
                float3 smokeBase = lerp(_ShadowTint.rgb, _SmokeAlbedo.rgb, lightShade);
                float3 litSmoke = smokeBase * (directLight + ambientGI);

                float3 viewDirWS = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float rimFactor = pow(1.0 - saturate(abs(dot(nWS, viewDirWS))), max(0.5, _FresnelPower)) * 0.15;
                litSmoke += _SmokeAlbedo.rgb * (mainLightCol * rimFactor * _LightingResponse);

                float fireLuma = dot(fireAlpha.rgb, float3(0.30, 0.59, 0.11));
                float combinedTemp = lerp(tempVal, saturate(max(fireLuma * 1.15, tempVal * 0.90)), _UseFireAlphaMap);
                float fireMask = saturate((combinedTemp - _TempThreshold) / max(0.001, 1.0 - _TempThreshold));
                fireMask = pow(fireMask, _TempGamma);

                float3 nativeFire = lerp(
                    _EmissionColor.rgb * fireMask,
                    fireAlpha.rgb * _EmissionColor.rgb * lerp(0.72, 1.35, fireMask),
                    _UseFireAlphaMap);

                float3 rampColor = tex2D(_TempRamp, float2(saturate(fireMask), 0.5)).rgb;
                float3 lutFire = rampColor * (fireMask * (0.45 + 0.85 * saturate(fireLuma * 1.6 + tempVal * 0.6)));

                float3 emission = lerp(nativeFire, lutFire, _UseTempRamp) * (_EmissionIntensity * _FireDecay);
                emission = emission / (1.0 + 0.18 * emission);

                float scatterMask = saturate(tempVal * 0.75 + fireLuma * 0.5) * bbf.r;
                float3 internalScatter = lerp(_EmissionColor.rgb, rampColor, _UseTempRamp) * (scatterMask * _InternalScatter * _FireDecay);

                float3 finalColor = (litSmoke + internalScatter + emission) * i.color.rgb;
                finalColor = ApplyVfxColorGrading(finalColor, _HueShiftDegrees, _SaturationScale, _ContrastGamma);
                UNITY_APPLY_FOG(i.fogCoord, finalColor);

                float srcAlpha = lerp(rlt.a, fireAlpha.a, _UseFireAlphaMap);
                float alpha = saturate(srcAlpha * _AlphaScale) * i.color.a;
                if (_AlphaErosion > 0.001)
                {
                    alpha = smoothstep(_AlphaErosion, _AlphaErosion + max(0.01, _ErosionSoftness), alpha);
                }

                if (_EnableSoftParticles > 0.5)
                {
                    float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
                    float partZ = i.screenPos.z;
                    float depthFade = saturate((sceneZ - partZ) / max(0.01, _SoftParticleFade));
                    alpha *= depthFade;
                }

                return fixed4(finalColor, saturate(alpha));
            }
            ENDCG
        }
    }
    FallBack "Particles/Standard Unlit"
}
