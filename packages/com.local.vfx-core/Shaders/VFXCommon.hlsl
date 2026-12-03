#ifndef LOCAL_VFX_CORE_COMMON_INCLUDED
#define LOCAL_VFX_CORE_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// -----------------------------------------------------------------------------
// UV & Procedural Flow Helpers
// -----------------------------------------------------------------------------

// Scrolls UVs with frac() periodicity on the offset to avoid float precision
// degradation in long-running sessions (safe for seamless tiling textures).
float2 VFXScrollUV(float2 uv, float2 speed)
{
    return uv + frac(speed * _Time.y);
}

// Converts a [0,1] noise/RG distortion sample into a centered [-1,1] UV offset.
float2 VFXComputeDistortOffset(half2 noiseRG, float strength)
{
    return (float2(noiseRG) * 2.0 - 1.0) * strength;
}

// -----------------------------------------------------------------------------
// Dissolve & Edge Highlight
// -----------------------------------------------------------------------------

// Smooth, artifact-free dissolve:
// - amount == 0 -> alpha == 1, edgeMask == 0 (no premature burn edge)
// - amount == 1 -> alpha == 0, edgeMask == 0 (no leftover rim)
half VFXComputeDissolve(half noiseVal, half amount, half softness, half edgeWidth, out half edgeMask)
{
    half safeSoft = max(softness, (half)0.001);
    half safeEdge = max(edgeWidth, (half)0.0);

    half totalSpan = (half)1.0 + safeSoft * (half)2.0 + safeEdge;
    half threshold = saturate(amount) * totalSpan - safeSoft - safeEdge;

    half alphaMask = smoothstep(threshold, threshold + safeSoft, noiseVal);
    half innerMask = smoothstep(threshold + safeEdge, threshold + safeEdge + safeSoft, noiseVal);

    half edgeEnable = step((half)0.0001, safeEdge)
                    * smoothstep((half)0.0, (half)0.02, amount)
                    * smoothstep((half)1.0, (half)0.98, amount);
    edgeMask = saturate(alphaMask - innerMask) * edgeEnable;
    return alphaMask;
}

// -----------------------------------------------------------------------------
// 256x4 (or NxM) LUT Color Remapping
// -----------------------------------------------------------------------------

// Samples a horizontal gradient LUT (default 256x4).
// Row 0 maps to the TOP row of the texture, matching visual PNG layout.
// Half-texel clamping on U prevents wrap bleeding at 0 and 1.
half4 VFXSampleLUT(TEXTURE2D_PARAM(lutTex, lutSampler), half value, half rowIndex, half rowCount)
{
    half safeRows = max(rowCount, (half)1.0);
    half clampedRow = clamp(rowIndex, (half)0.0, safeRows - (half)1.0);

    half u = clamp(value, (half)(0.5 / 256.0), (half)(1.0 - 0.5 / 256.0));
    half v = (half)1.0 - (clampedRow + (half)0.5) / safeRows;

    return SAMPLE_TEXTURE2D(lutTex, lutSampler, float2(u, v));
}

// -----------------------------------------------------------------------------
// Fresnel Helper
// -----------------------------------------------------------------------------

// Computes Fresnel rim (invert = 0) or core glow (invert = 1).
half VFXComputeFresnel(half3 normalWS, half3 viewDirWS, half power, half bias, half invert)
{
    half ndotv = saturate(dot(normalWS, viewDirWS));
    half rim = (half)1.0 - ndotv;
    half baseTerm = lerp(rim, ndotv, saturate(invert));
    half fresnel = (baseTerm > (half)1e-5) ? pow(baseTerm, max(power, (half)0.01)) : (half)0.0;
    return saturate(bias + ((half)1.0 - bias) * fresnel);
}

// -----------------------------------------------------------------------------
// Ribbon / Trail Masking
// -----------------------------------------------------------------------------

// Computes soft fade along trail axis (u: 0 = tail, 1 = head) and width axis (v: 0..1 edges).
half VFXComputeRibbonMask(float2 uv, half headFade, half tailFade, half edgeFade)
{
    half tailMask = (tailFade > (half)1e-4) ? smoothstep((half)0.0, tailFade, (half)uv.x) : (half)1.0;
    half headMask = (headFade > (half)1e-4) ? smoothstep((half)0.0, headFade, (half)(1.0 - uv.x)) : (half)1.0;

    half distFromEdge = (half)min(uv.y, 1.0 - uv.y) * (half)2.0; // 0 at sides, 1 at center
    half sideMask = (edgeFade > (half)1e-4) ? smoothstep((half)0.0, edgeFade, distFromEdge) : (half)1.0;

    return saturate(tailMask * headMask * sideMask);
}

// -----------------------------------------------------------------------------
// Fog Helper (Additive-Safe)
// -----------------------------------------------------------------------------

// For additive blending (_DstBlend == One), fade toward black instead of fog color
// so distant glows vanish cleanly rather than forming fog-colored cards.
half3 VFXApplyFog(half3 color, float fogFactor, half additiveFog)
{
    half3 alphaFogged = MixFog(color, fogFactor);
    half3 addFogged = MixFogColor(color, half3(0.0, 0.0, 0.0), fogFactor);
    return lerp(alphaFogged, addFogged, saturate(additiveFog));
}

// -----------------------------------------------------------------------------
// Depth Helpers (opt-in via #define VFX_USE_DEPTH_TEXTURE before include)
// -----------------------------------------------------------------------------

#ifdef VFX_USE_DEPTH_TEXTURE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

// Returns linear eye depth from _CameraDepthTexture for both perspective and orthographic cameras.
float VFXSampleSceneEyeDepth(float2 screenUV)
{
    float rawDepth = SampleSceneDepth(screenUV);
    #if UNITY_REVERSED_Z
        float orthoDepth = lerp(_ProjectionParams.z, _ProjectionParams.y, rawDepth);
    #else
        float orthoDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
    #endif
    float perspDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
    return lerp(perspDepth, orthoDepth, unity_OrthoParams.w);
}

// Soft particle fade to prevent hard clipping intersections with opaque geometry.
half VFXComputeSoftParticleFade(float2 screenUV, float surfaceEyeDepth, float fadeDistance)
{
    if (fadeDistance <= 1e-4)
    {
        return (half)1.0;
    }
    float sceneEyeDepth = VFXSampleSceneEyeDepth(screenUV);
    return (half)saturate((sceneEyeDepth - surfaceEyeDepth) / max(fadeDistance, 1e-4));
}

// Returns [0,1] intersection band highlight where geometry meets opaque scene surfaces.
half VFXComputeDepthIntersection(float2 screenUV, float surfaceEyeDepth, float intersectionDepth, float intersectionPower)
{
    if (intersectionDepth <= 1e-4)
    {
        return (half)0.0;
    }
    float sceneEyeDepth = VFXSampleSceneEyeDepth(screenUV);
    float depthDiff = max(0.0, sceneEyeDepth - surfaceEyeDepth);
    half band = (half)(1.0 - saturate(depthDiff / max(intersectionDepth, 1e-4)));
    return (band > (half)1e-5) ? pow(band, max((half)intersectionPower, (half)0.01)) : (half)0.0;
}
#endif

#endif // LOCAL_VFX_CORE_COMMON_INCLUDED
