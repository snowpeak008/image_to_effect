"""Authoritative 8-Domain, 64-Parameter Self-Describing Schema for VFX-Forge v2.0.

Synchronized 1:1 with Packages/com.vfxforge.core/Runtime/Layer3_Style/VfxParamId.cs
while preserving full backward compatibility with v1.0 qualified keys (e.g.
"spatial.uniformScale", "visual.erosionSharpness", "quality.decalLifetimeSeconds").
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional, Sequence, Tuple

BILLBOARD_MODES: Tuple[str, ...] = (
    "CameraFacingWorldUp",
    "NormalAxisLocked",
    "SurfacePlaneAligned",
)

SURFACE_KINDS: Tuple[str, ...] = (
    "Default",
    "Stone",
    "Metal",
    "Wood",
    "Flesh",
    "Water",
    "Ground",
    "Energy",
)

QUALITY_PRESETS: Tuple[str, ...] = (
    "PC_Ultra",
    "Console_High",
    "Mobile_Mid",
    "Mobile_Low",
    "WebGL_Lite",
)

LOD_TIERS: Tuple[str, ...] = (
    "High",
    "Medium",
    "Low",
)

PARAM_DOMAINS: Tuple[str, ...] = (
    "Spatial & Surface",
    "Timing & Choreography",
    "Visual & Color Grading",
    "Shader & Material Stylization",
    "Physics & Kinematics",
    "Lighting & Post-FX Feedback",
    "Platform Quality & LOD",
    "Gameplay & Audio Hooks",
)


@dataclass(frozen=True)
class ParameterSpec:
    index: int
    id: str
    qualified_id: str
    domain: str
    param_type: str  # Float | Int | Bool | Color | ColorHdr | Enum
    default_value: Any
    min_value: float
    max_value: float
    unit: str
    description: str
    enum_values: Tuple[str, ...] = ()
    legacy_aliases: Tuple[str, ...] = ()

    @property
    def all_keys(self) -> Tuple[str, ...]:
        keys = [self.id, self.qualified_id, *self.legacy_aliases]
        return tuple(dict.fromkeys(keys))

    def to_dict(self) -> Dict[str, Any]:
        d: Dict[str, Any] = {
            "index": self.index,
            "id": self.id,
            "qualifiedId": self.qualified_id,
            "category": self.domain,
            "domain": self.domain,
            "type": self.param_type,
            "minValue": self.min_value,
            "maxValue": self.max_value,
            "defaultValue": self.default_value,
            "unit": self.unit,
            "description": self.description,
        }
        if self.enum_values:
            d["enumValues"] = list(self.enum_values)
        if self.legacy_aliases:
            d["legacyAliases"] = list(self.legacy_aliases)
        return d


def _build_specs() -> Tuple[ParameterSpec, ...]:
    raw: List[Tuple[Any, ...]] = [
        # 1. Spatial & Surface (12)
        ("uniformScale", "spatial.uniformScale", "Spatial & Surface", "Float", 1.0, 0.1, 10.0, "ratio",
         "Uniform root transform scale multiplier applied to the entire VFX instance.", (), ()),
        ("aoeRadiusMeters", "spatial.aoeRadiusMeters", "Spatial & Surface", "Float", 2.5, 0.2, 20.0, "m",
         "Target AoE / shockwave / shield radius in meters; preserves Layer 4 1.0~1.3x ground-decal lock.", (), ()),
        ("beamLengthMeters", "spatial.beamLengthMeters", "Spatial & Surface", "Float", 4.0, 0.5, 60.0, "m",
         "Projectile trajectory or continuous beam reach length in meters.", (), ()),
        ("arcAngleDegrees", "spatial.arcAngleDegrees", "Spatial & Surface", "Float", 240.0, 30.0, 360.0, "deg",
         "Slash or radial sweep angular span in degrees.", (), ()),
        ("heightScale", "spatial.heightScale", "Spatial & Surface", "Float", 1.0, 0.2, 5.0, "ratio",
         "Independent vertical (Y-axis) height scale for columns, tornadoes, plumes, and portals.", (), ()),
        ("yawOffsetDegrees", "spatial.yawOffsetDegrees", "Spatial & Surface", "Float", 0.0, -180.0, 180.0, "deg",
         "Additional local yaw (Y-axis) rotation offset in degrees.", (), ()),
        ("pitchOffsetDegrees", "spatial.pitchOffsetDegrees", "Spatial & Surface", "Float", 0.0, -90.0, 90.0, "deg",
         "Additional local pitch (X-axis) rotation offset in degrees.", (), ()),
        ("rollOffsetDegrees", "spatial.rollOffsetDegrees", "Spatial & Surface", "Float", 0.0, -180.0, 180.0, "deg",
         "Additional local roll (Z-axis) bank/tilt rotation offset in degrees.", (), ()),
        ("surfaceOffsetMeters", "spatial.surfaceOffsetMeters", "Spatial & Surface", "Float", 0.02, 0.005, 0.2, "m",
         "Outward offset along HitNormal in meters to prevent Z-fighting on flush surface decals.", (), ()),
        ("flipbookOriginUvY", "spatial.flipbookOriginUvY", "Spatial & Surface", "Float", 0.21, 0.0, 1.0, "uv",
         "Normalized UV Y pivot coordinate of the flipbook eruption origin (0=bottom, 1=top).", (), ()),
        ("billboardMode", "spatial.billboardMode", "Spatial & Surface", "Enum", 0, 0, 2, "enum",
         "Volumetric billboard orientation policy: 0=CameraFacingWorldUp, 1=NormalAxisLocked, 2=SurfacePlaneAligned.",
         BILLBOARD_MODES, ()),
        ("surfaceKind", "spatial.surfaceKind", "Spatial & Surface", "Enum", 0, 0, 7, "enum",
         "Struck surface material kind: 0=Default..7=Energy.", SURFACE_KINDS, ()),

        # 2. Timing & Choreography (10)
        ("tempoScale", "timing.tempoScale", "Timing & Choreography", "Float", 1.0, 0.2, 4.0, "x",
         "Global playback speed multiplier affecting director timeline, cues, and particle speed.", (), ()),
        ("startDelaySeconds", "timing.startDelaySeconds", "Timing & Choreography", "Float", 0.0, 0.0, 5.0, "s",
         "Initial pre-ignition delay before the VFX begins emitting.", (), ()),
        ("startDuration", "timing.startDuration", "Timing & Choreography", "Float", 0.5, 0.0, 5.0, "s",
         "Start / emergence phase duration in seconds for StartLoopEnd lifecycles.", (), ()),
        ("loopDuration", "timing.loopDuration", "Timing & Choreography", "Float", 1.5, 0.0, 60.0, "s",
         "Sustained loop duration in seconds before graceful end transition (0 = infinite until Stop).", (), ()),
        ("endDuration", "timing.endDuration", "Timing & Choreography", "Float", 0.6, 0.05, 5.0, "s",
         "Dissipation / fade-out tail duration in seconds.", (), ()),
        ("castDuration", "timing.castDuration", "Timing & Choreography", "Float", 0.35, 0.0, 5.0, "s",
         "Anticipation / cast charge-up duration in seconds for CastTravelImpact lifecycles.", (), ()),
        ("travelSpeedMetersPerSec", "timing.travelSpeedMetersPerSec", "Timing & Choreography", "Float", 9.0, 1.0, 120.0, "m/s",
         "Projectile travel speed in meters per second.", (), ()),
        ("impactDelaySeconds", "timing.impactDelaySeconds", "Timing & Choreography", "Float", 0.0, 0.0, 5.0, "s",
         "Optional delay before impact payload detonation.", (), ()),
        ("fadeInRatio", "timing.fadeInRatio", "Timing & Choreography", "Float", 0.15, 0.01, 0.8, "ratio",
         "Normalized duration ratio allocated to smooth alpha/scale ramp-in.", (), ()),
        ("deterministicSeed", "timing.deterministicSeed", "Timing & Choreography", "Int", 1337, 0, 999999, "seed",
         "Deterministic PRNG seed for reproducible particle/debris/lightning simulation.", (), ()),

        # 3. Visual & Color Grading (10)
        ("primaryColorHdr", "visual.primaryColorHdr", "Visual & Color Grading", "ColorHdr", [2.4, 0.75, 0.18, 1.0], 0.0, 16.0, "hdr-rgba",
         "Primary HDR emissive color (_PrimaryColor / _EmissionColor).", (), ()),
        ("secondaryColorHdr", "visual.secondaryColorHdr", "Visual & Color Grading", "ColorHdr", [1.1, 0.25, 0.05, 1.0], 0.0, 16.0, "hdr-rgba",
         "Secondary HDR rim / cooled ember color (_SecondaryColor).", (), ()),
        ("tertiaryAccentColorHdr", "visual.tertiaryAccentColorHdr", "Visual & Color Grading", "ColorHdr", [3.0, 1.8, 0.6, 1.0], 0.0, 16.0, "hdr-rgba",
         "Tertiary incandescent core / spark highlight HDR color (_CoreHotColor).", (), ()),
        ("smokeAlbedoTint", "visual.smokeAlbedoTint", "Visual & Color Grading", "Color", [0.38, 0.34, 0.32, 1.0], 0.0, 1.0, "rgba",
         "6-Way lit smoke base albedo tint (_SmokeAlbedo).", (), ()),
        ("smokeShadowTint", "visual.smokeShadowTint", "Visual & Color Grading", "Color", [0.08, 0.07, 0.09, 1.0], 0.0, 1.0, "rgba",
         "6-Way lit smoke deep shadow tint (_ShadowTint).", (), ()),
        ("emissionGain", "visual.emissionGain", "Visual & Color Grading", "Float", 1.0, 0.0, 8.0, "gain",
         "Runtime multiplier applied to HDR emissive radiance.", (), ()),
        ("alphaScale", "visual.alphaScale", "Visual & Color Grading", "Float", 1.0, 0.0, 3.0, "ratio",
         "Runtime opacity multiplier across smoke, erosion meshes, ribbons, and decals.", (), ()),
        ("hueShiftDegrees", "visual.hueShiftDegrees", "Visual & Color Grading", "Float", 0.0, -180.0, 180.0, "deg",
         "Bounded HSV hue shift in degrees applied via MaterialPropertyBlock (_HueShiftDegrees).", (), ()),
        ("saturationScale", "visual.saturationScale", "Visual & Color Grading", "Float", 1.0, 0.0, 2.5, "ratio",
         "Color saturation multiplier applied via MaterialPropertyBlock (_SaturationScale).", (), ()),
        ("contrastGamma", "visual.contrastGamma", "Visual & Color Grading", "Float", 1.0, 0.3, 3.0, "gamma",
         "Emissive and alpha contrast gamma curve (_ContrastGamma).", (), ()),

        # 4. Shader & Material Stylization (10)
        ("erosionSharpness", "shader.erosionSharpness", "Shader & Material Stylization", "Float", 0.35, 0.05, 2.0, "ratio",
         "Dissolve / erosion edge sharpness multiplier.", (), ("visual.erosionSharpness",)),
        ("erosionSoftness", "shader.erosionSoftness", "Shader & Material Stylization", "Float", 0.18, 0.01, 0.8, "ratio",
         "Dissolve feathering smoothness width (_ErosionSoftness).", (), ()),
        ("distortionStrength", "shader.distortionStrength", "Shader & Material Stylization", "Float", 1.0, 0.0, 2.0, "ratio",
         "UV domain-warp / heat-haze distortion intensity scale.", (), ("visual.distortionStrength",)),
        ("lightingResponse", "shader.lightingResponse", "Shader & Material Stylization", "Float", 1.2, 0.0, 3.0, "ratio",
         "6-Way directional light response multiplier (_LightingResponse).", (), ("visual.lightingResponse",)),
        ("ambientGiStrength", "shader.ambientGiStrength", "Shader & Material Stylization", "Float", 0.55, 0.0, 2.0, "ratio",
         "Ambient / spherical-harmonics GI fill contribution on volumetric smoke.", (), ()),
        ("softParticleFade", "shader.softParticleFade", "Shader & Material Stylization", "Float", 0.35, 0.01, 3.0, "m",
         "Depth-intersection soft-particle fade distance in meters.", (), ("visual.softParticleFade",)),
        ("fresnelPower", "shader.fresnelPower", "Shader & Material Stylization", "Float", 2.2, 0.5, 8.0, "exp",
         "Fresnel rim power for shields, portals, shockwaves, and aura shells (_FresnelPower).", (), ()),
        ("flowScrollSpeedU", "shader.flowScrollSpeedU", "Shader & Material Stylization", "Float", 0.0, -5.0, 5.0, "uv/s",
         "Horizontal UV scroll velocity on erosion meshes and trails.", (), ()),
        ("flowScrollSpeedV", "shader.flowScrollSpeedV", "Shader & Material Stylization", "Float", 0.45, -5.0, 5.0, "uv/s",
         "Vertical UV scroll velocity on beams, pillars, tornadoes, and portals.", (), ()),
        ("noiseTilingScale", "shader.noiseTilingScale", "Shader & Material Stylization", "Float", 1.0, 0.2, 8.0, "ratio",
         "Procedural/sampled noise UV tiling multiplier (_NoiseTilingScale).", (), ()),

        # 5. Physics & Kinematics (6)
        ("gravityMultiplier", "physics.gravityMultiplier", "Physics & Kinematics", "Float", 1.0, -2.0, 5.0, "g",
         "Gravity modifier for debris chunks, sparks, and embers (negative values rise).", (), ()),
        ("airDrag", "physics.airDrag", "Physics & Kinematics", "Float", 0.4, 0.0, 10.0, "1/s",
         "Linear aerodynamic drag damping applied to ballistic sparks and debris.", (), ()),
        ("burstInitialSpeed", "physics.burstInitialSpeed", "Physics & Kinematics", "Float", 4.5, 0.0, 30.0, "m/s",
         "Initial radial/hemispheric burst launch velocity for particle swarms.", (), ()),
        ("angularSpinSpeed", "physics.angularSpinSpeed", "Physics & Kinematics", "Float", 90.0, -720.0, 720.0, "deg/s",
         "Rotational spin speed in degrees/sec for vortex meshes, sigils, and debris.", (), ()),
        ("bounceElasticity", "physics.bounceElasticity", "Physics & Kinematics", "Float", 0.35, 0.0, 1.0, "ratio",
         "Surface collision bounce restitution coefficient for debris.", (), ()),
        ("turbulenceStrength", "physics.turbulenceStrength", "Physics & Kinematics", "Float", 0.6, 0.0, 5.0, "m/s2",
         "Curl-noise turbulence displacement amplitude for embers and mist.", (), ()),

        # 6. Lighting & Post-FX Feedback (6)
        ("enableDynamicLight", "feedback.enableDynamicLight", "Lighting & Post-FX Feedback", "Bool", True, 0.0, 1.0, "bool",
         "Enable director-driven transient PointLight pulse.", (), ()),
        ("lightIntensityScale", "feedback.lightIntensityScale", "Lighting & Post-FX Feedback", "Float", 1.0, 0.0, 4.0, "ratio",
         "Transient PointLight intensity multiplier.", (), ()),
        ("lightRangeScale", "feedback.lightRangeScale", "Lighting & Post-FX Feedback", "Float", 1.0, 0.2, 4.0, "ratio",
         "Transient PointLight attenuation radius multiplier.", (), ()),
        ("enableCameraShake", "feedback.enableCameraShake", "Lighting & Post-FX Feedback", "Bool", True, 0.0, 1.0, "bool",
         "Emit deterministic camera-shake impulse cue on impact/burst.", (), ()),
        ("cameraShakeAmplitude", "feedback.cameraShakeAmplitude", "Lighting & Post-FX Feedback", "Float", 0.06, 0.0, 0.5, "m",
         "Peak camera-shake displacement amplitude.", (), ()),
        ("cameraShakeDuration", "feedback.cameraShakeDuration", "Lighting & Post-FX Feedback", "Float", 0.16, 0.0, 1.0, "s",
         "Camera-shake impulse decay duration in seconds.", (), ()),

        # 7. Platform Quality & LOD (6)
        ("qualityPreset", "quality.qualityPreset", "Platform Quality & LOD", "Enum", 1, 0, 4, "enum",
         "Cross-platform quality profile: 0=PC_Ultra, 1=Console_High, 2=Mobile_Mid, 3=Mobile_Low, 4=WebGL_Lite.",
         QUALITY_PRESETS, ()),
        ("lodTier", "quality.lodTier", "Platform Quality & LOD", "Enum", 0, 0, 2, "enum",
         "Runtime LOD detail tier: 0=High, 1=Medium, 2=Low.", LOD_TIERS, ()),
        ("particleRateMultiplier", "quality.particleRateMultiplier", "Platform Quality & LOD", "Float", 1.0, 0.0, 2.0, "ratio",
         "Global particle emission count multiplier for platform scaling.", (), ()),
        ("enableDistortionPass", "quality.enableDistortionPass", "Platform Quality & LOD", "Bool", True, 0.0, 1.0, "bool",
         "Toggle screen-space heat distortion pass (disable on mobile/WebGL).", (), ()),
        ("enableDebris", "quality.enableDebris", "Platform Quality & LOD", "Bool", True, 0.0, 1.0, "bool",
         "Toggle 3D ballistic debris chunk particle layer.", (), ()),
        ("enableDecal", "quality.enableDecal", "Platform Quality & LOD", "Bool", True, 0.0, 1.0, "bool",
         "Toggle flush ground/surface impact crater decal layer.", (), ()),

        # 8. Gameplay & Audio Hooks (4)
        ("decalLifetimeSeconds", "gameplay.decalLifetimeSeconds", "Gameplay & Audio Hooks", "Float", 3.0, 0.2, 30.0, "s",
         "Persistence lifetime of the surface crater/scorch decal before fade-out.", (), ("quality.decalLifetimeSeconds",)),
        ("hitStopMs", "gameplay.hitStopMs", "Gameplay & Audio Hooks", "Float", 0.0, 0.0, 250.0, "ms",
         "Recommended impact hit-stop freeze frame duration in milliseconds.", (), ()),
        ("sfxCueId", "gameplay.sfxCueId", "Gameplay & Audio Hooks", "Int", 0, 0, 9999, "id",
         "Numeric audio cue identifier dispatched via OnGameplayCue('sfx', id).", (), ()),
        ("damageRadiusSyncRatio", "gameplay.damageRadiusSyncRatio", "Gameplay & Audio Hooks", "Float", 1.0, 0.5, 2.0, "ratio",
         "Visual-to-gameplay hitbox radius ratio lock for telegraphs and AoE zones.", (), ()),
    ]

    specs = tuple(
        ParameterSpec(
            index=idx,
            id=row[0],
            qualified_id=row[1],
            domain=row[2],
            param_type=row[3],
            default_value=row[4],
            min_value=float(row[5]),
            max_value=float(row[6]),
            unit=row[7],
            description=row[8],
            enum_values=row[9],
            legacy_aliases=row[10],
        )
        for idx, row in enumerate(raw)
    )
    assert len(specs) == 64, f"Expected exactly 64 VFX-Forge parameters, got {len(specs)}"
    return specs


PARAMETERS_64: Tuple[ParameterSpec, ...] = _build_specs()

PARAM_BY_ID: Dict[str, ParameterSpec] = {p.id: p for p in PARAMETERS_64}
PARAM_LOOKUP: Dict[str, ParameterSpec] = {}
for _p in PARAMETERS_64:
    for _k in _p.all_keys:
        PARAM_LOOKUP[_k] = _p
        PARAM_LOOKUP[_k.lower()] = _p


def resolve_param(key: str) -> Optional[ParameterSpec]:
    if not isinstance(key, str):
        return None
    return PARAM_LOOKUP.get(key) or PARAM_LOOKUP.get(key.lower())


def canonical_param_id(key: str) -> Optional[str]:
    spec = resolve_param(key)
    return spec.id if spec else None


def _coerce_color_array(value: Any) -> Optional[List[float]]:
    if isinstance(value, (list, tuple)) and len(value) in (3, 4):
        try:
            arr = [float(x) for x in value]
        except (TypeError, ValueError):
            return None
        if len(arr) == 3:
            arr.append(1.0)
        return arr
    if isinstance(value, dict) and {"r", "g", "b"}.issubset(value.keys()):
        try:
            return [
                float(value["r"]),
                float(value["g"]),
                float(value["b"]),
                float(value.get("a", 1.0)),
            ]
        except (TypeError, ValueError):
            return None
    return None


def validate_parameter_value(key: str, value: Any) -> Tuple[bool, Optional[str], Any]:
    """Validate (key, value) against the 64-parameter schema.

    Returns (is_valid, error_message, normalized_value).
    """
    spec = resolve_param(key)
    if spec is None:
        return False, f"Unknown parameter '{key}'. Must be one of the 64 canonical VfxParamId keys.", None

    t = spec.param_type
    if t == "Bool":
        if not isinstance(value, bool):
            return False, f"Parameter '{spec.id}' expects boolean, got {type(value).__name__}.", None
        return True, None, value

    if t == "Int":
        if isinstance(value, bool) or not isinstance(value, int):
            return False, f"Parameter '{spec.id}' expects integer, got {type(value).__name__}.", None
        if value < int(spec.min_value) or value > int(spec.max_value):
            return (
                False,
                f"Parameter '{spec.id}'={value} out of allowed range [{int(spec.min_value)}, {int(spec.max_value)}].",
                None,
            )
        return True, None, int(value)

    if t == "Float":
        if isinstance(value, bool) or not isinstance(value, (int, float)):
            return False, f"Parameter '{spec.id}' expects float, got {type(value).__name__}.", None
        fval = float(value)
        if fval < spec.min_value or fval > spec.max_value:
            return (
                False,
                f"Parameter '{spec.id}'={fval} out of allowed range [{spec.min_value}, {spec.max_value}].",
                None,
            )
        return True, None, fval

    if t == "Enum":
        if isinstance(value, str):
            for idx, name in enumerate(spec.enum_values):
                if value == name or value.lower() == name.lower():
                    return True, None, name
            return (
                False,
                f"Parameter '{spec.id}'='{value}' not in allowed enum values {list(spec.enum_values)}.",
                None,
            )
        if isinstance(value, int) and not isinstance(value, bool):
            if int(spec.min_value) <= value <= int(spec.max_value):
                return True, None, spec.enum_values[value]
            return (
                False,
                f"Parameter '{spec.id}'={value} out of enum index range [{int(spec.min_value)}, {int(spec.max_value)}].",
                None,
            )
        return False, f"Parameter '{spec.id}' expects enum string or int.", None

    if t in ("Color", "ColorHdr"):
        arr = _coerce_color_array(value)
        if arr is None:
            return False, f"Parameter '{spec.id}' expects [r,g,b(,a)] or {{r,g,b(,a)}}.", None
        max_c = 16.0 if t == "ColorHdr" else 1.0
        for ci, comp in enumerate(arr):
            hi = 1.0 if ci == 3 else max_c
            if comp < 0.0 or comp > hi:
                return (
                    False,
                    f"Parameter '{spec.id}' component[{ci}]={comp} out of range [0.0, {hi}].",
                    None,
                )
        return True, None, arr

    return False, f"Unsupported parameter type '{t}'.", None


def clamp_parameter_value(key: str, value: Any) -> Any:
    """Clamp a value safely into the parameter's defined bounds."""
    spec = resolve_param(key)
    if spec is None:
        raise KeyError(f"Unknown parameter: {key}")

    t = spec.param_type
    if t == "Bool":
        return bool(value)
    if t == "Int":
        iv = int(round(float(value)))
        return max(int(spec.min_value), min(int(spec.max_value), iv))
    if t == "Float":
        fv = float(value)
        return max(spec.min_value, min(spec.max_value, fv))
    if t == "Enum":
        if isinstance(value, str):
            for name in spec.enum_values:
                if value.lower() == name.lower():
                    return name
            return spec.enum_values[int(spec.default_value)]
        iv = max(int(spec.min_value), min(int(spec.max_value), int(value)))
        return spec.enum_values[iv]
    if t in ("Color", "ColorHdr"):
        arr = _coerce_color_array(value)
        if arr is None:
            return list(spec.default_value)
        max_c = 16.0 if t == "ColorHdr" else 1.0
        return [
            max(0.0, min(1.0 if i == 3 else max_c, c))
            for i, c in enumerate(arr)
        ]
    return spec.default_value


def describe_parameters(
    category: Optional[str] = None,
    query: Optional[str] = None,
) -> Dict[str, Any]:
    """Filter and return self-describing metadata for the 64 parameters."""
    cat_q = (category or "").strip().lower()
    kw_q = (query or "").strip().lower()

    matched: List[Dict[str, Any]] = []
    for p in PARAMETERS_64:
        if cat_q and cat_q not in p.domain.lower() and cat_q not in p.qualified_id.split(".")[0].lower():
            continue
        if kw_q:
            hay = " ".join([p.id, p.qualified_id, p.domain, p.description, p.param_type, p.unit]).lower()
            if kw_q not in hay:
                continue
        matched.append(p.to_dict())

    domain_counts: Dict[str, int] = {}
    for d in PARAM_DOMAINS:
        domain_counts[d] = sum(1 for p in PARAMETERS_64 if p.domain == d)

    return {
        "schemaVersion": "2.0.0",
        "totalParameters": len(PARAMETERS_64),
        "matchedCount": len(matched),
        "domains": [
            {"name": d, "count": domain_counts[d]}
            for d in PARAM_DOMAINS
        ],
        "parameters": matched,
    }


def build_parameters_schema_document() -> Dict[str, Any]:
    """Build the authoritative Schemas/vfx_parameters.schema.json document."""
    return {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": "https://vfx-forge.local/schemas/vfx_parameters.schema.json",
        "title": "VFX-Forge v2.0 Authoritative 64-Parameter Metadata Registry",
        "description": (
            "Complete 8-domain, 64-parameter self-describing runtime parameter registry synchronized 1:1 "
            "with VFXForge.Core.Layer3.VfxParamId (Unity 6 URP 17 / Unity 2022 URP 14 / Built-in / Godot / Unreal / Three.js)."
        ),
        "schemaVersion": "2.0.0",
        "totalParameters": len(PARAMETERS_64),
        "domainCount": len(PARAM_DOMAINS),
        "domains": [
            {
                "name": domain,
                "count": sum(1 for p in PARAMETERS_64 if p.domain == domain),
                "parameterIds": [p.id for p in PARAMETERS_64 if p.domain == domain],
            }
            for domain in PARAM_DOMAINS
        ],
        "enumDefinitions": {
            "billboardMode": list(BILLBOARD_MODES),
            "surfaceKind": list(SURFACE_KINDS),
            "qualityPreset": list(QUALITY_PRESETS),
            "lodTier": list(LOD_TIERS),
        },
        "parameters": [p.to_dict() for p in PARAMETERS_64],
    }


def build_recipe_default_parameters_json_schema() -> Dict[str, Any]:
    """Build JSON Schema property definitions accepting both canonical short IDs and qualified/v1 aliases."""
    props: Dict[str, Any] = {}
    for p in PARAMETERS_64:
        if p.param_type == "Float":
            schema_obj: Dict[str, Any] = {
                "type": "number",
                "minimum": p.min_value,
                "maximum": p.max_value,
                "default": p.default_value,
                "description": p.description,
            }
        elif p.param_type == "Int":
            schema_obj = {
                "type": "integer",
                "minimum": int(p.min_value),
                "maximum": int(p.max_value),
                "default": int(p.default_value),
                "description": p.description,
            }
        elif p.param_type == "Bool":
            schema_obj = {
                "type": "boolean",
                "default": bool(p.default_value),
                "description": p.description,
            }
        elif p.param_type == "Enum":
            schema_obj = {
                "oneOf": [
                    {"type": "string", "enum": list(p.enum_values)},
                    {"type": "integer", "minimum": int(p.min_value), "maximum": int(p.max_value)},
                ],
                "description": p.description,
            }
        elif p.param_type == "ColorHdr":
            schema_obj = {"$ref": "vfx_style_profile.schema.json#/$defs/colorHdr"}
        else:
            schema_obj = {"$ref": "vfx_style_profile.schema.json#/$defs/colorLdr"}

        for k in p.all_keys:
            props[k] = schema_obj
    return props


def all_accepted_param_keys() -> List[str]:
    keys: List[str] = []
    for p in PARAMETERS_64:
        for k in p.all_keys:
            if k not in keys:
                keys.append(k)
    return keys
