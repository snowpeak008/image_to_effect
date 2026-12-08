Shader "VFXForge/BuiltIn/SurfaceImpactDecal"
{
    Properties
    {
        _BaseMap ("Crater Albedo + Organic Alpha", 2D) = "white" {}
        _EmissiveMap ("Crater Magma / Frost Emissive", 2D) = "black" {}
        _NormalMap ("Crater Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1.0

        _AlbedoTint ("Charred Ground Tint", Color) = (0.35, 0.30, 0.28, 1)
        [HDR] _PrimaryColor ("Hot Fissure HDR Color", Color) = (2.8, 0.85, 0.18, 1)
        [HDR] _SecondaryColor ("Cooled Ember HDR Color", Color) = (0.95, 0.14, 0.04, 1)
        _HeatDecay ("Heat Cooling (1=Incandescent, 0=Cooled)", Range(0, 1.5)) = 1.0
        _EmissionIntensity ("Emissive Intensity", Range(0, 8)) = 2.2
        _Opacity ("Global Opacity", Range(0, 2)) = 1.0
        _RadialFade ("Outer Edge Feather", Range(0.5, 1.0)) = 0.92
        _ErosionSoftness ("Fissure Edge Softness", Range(0.01, 0.8)) = 0.18
        _AmbientStrength ("Ambient GI Strength", Range(0, 2)) = 0.55
        _FresnelPower ("Glancing Edge Fresnel Power", Range(0.5, 8.0)) = 2.2
        _NoiseTilingScale ("Emissive Detail Tiling Scale", Range(0.2, 8.0)) = 1.0
        _FlowScrollSpeed ("Magma Pulse Flow Speed (XY)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _UseManualTime ("Use Manual Deterministic Time", Range(0, 1)) = 1.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _HueShiftDegrees ("Hue Shift Degrees", Range(-180, 180)) = 0.0
        _SaturationScale ("Saturation Scale", Range(0, 2.5)) = 1.0
        _ContrastGamma ("Contrast Gamma", Range(0.3, 3.0)) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (2=Back Exterior Only)", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull [_Cull]
        Offset -3, -3

        Pass
        {
            Name "VFXForgeBuiltInSurfaceDecalForward"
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
                float2 uv      : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos         : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 worldPos    : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 worldTan    : TEXCOORD3;
                float3 worldBitan  : TEXCOORD4;
                UNITY_FOG_COORDS(5)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            sampler2D _BaseMap;
            sampler2D _EmissiveMap;
            sampler2D _NormalMap;

            float _NormalStrength;
            float4 _AlbedoTint;
            float4 _PrimaryColor;
            float4 _SecondaryColor;
            float _HeatDecay;
            float _EmissionIntensity;
            float _Opacity;
            float _RadialFade;
            float _ErosionSoftness;
            float _AmbientStrength;
            float _FresnelPower;
            float _NoiseTilingScale;
            float4 _FlowScrollSpeed;
            float _UseManualTime;
            float _VfxTime;
            float _HueShiftDegrees;
            float _SaturationScale;
            float _ContrastGamma;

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
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);

                float detTime = _VfxTime * step(0.5, _UseManualTime);
                float4 albedoSample = tex2D(_BaseMap, i.uv);
                float2 emissiveUV = (i.uv - 0.5) * _NoiseTilingScale + 0.5 + _FlowScrollSpeed.xy * detTime;
                float3 emissiveSample = tex2D(_EmissiveMap, emissiveUV).rgb;
                float3 normalTS = UnpackNormalWithScale(tex2D(_NormalMap, i.uv), _NormalStrength);

                float3x3 tbn = float3x3(normalize(i.worldTan), normalize(i.worldBitan), normalize(i.worldNormal));
                float3 nWS = normalize(mul(normalTS, tbn));

                float3 mainLightDir = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = saturate(dot(nWS, mainLightDir) * 0.65 + 0.35);
                float3 litAlbedo = albedoSample.rgb * _AlbedoTint.rgb * (_LightColor0.rgb * ndl + ShadeSH9(float4(nWS, 1.0)) * _AmbientStrength + 0.06);

                float3 vWS = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float glancingRim = pow(1.0 - saturate(dot(nWS, vWS)), max(0.5, _FresnelPower)) * 0.20;

                float fissureRaw = dot(emissiveSample, float3(0.35, 0.50, 0.15)) * 1.4;
                float fissureMask = smoothstep(0.05, 0.05 + max(0.01, _ErosionSoftness), fissureRaw);
                float heatFactor = saturate(_HeatDecay);
                float3 fissureColor = lerp(_SecondaryColor.rgb * 0.45, _PrimaryColor.rgb, saturate(fissureMask * heatFactor * 1.25));
                float3 emission = fissureColor * (fissureMask * _EmissionIntensity * (0.18 + 0.82 * heatFactor)) + _SecondaryColor.rgb * (glancingRim * fissureMask * heatFactor);

                float radialDist = length(i.uv * 2.0 - 1.0);
                float radialGuard = 1.0 - smoothstep(_RadialFade, 0.99, radialDist);

                float3 graded = ApplyVfxColorGrading(litAlbedo + emission, _HueShiftDegrees, _SaturationScale, _ContrastGamma);
                UNITY_APPLY_FOG(i.fogCoord, graded);
                float finalAlpha = saturate(albedoSample.a * radialGuard * _Opacity);
                return fixed4(graded, finalAlpha);
            }
            ENDCG
        }
    }
    FallBack "Particles/Standard Unlit"
}
