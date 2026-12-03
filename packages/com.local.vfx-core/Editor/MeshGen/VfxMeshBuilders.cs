using System;
using UnityEngine;

namespace Local.VfxCore.Editor.MeshGen
{
    /// <summary>
    /// Procedural builders for the 8 standard frameless-VFX 3D meshes.
    /// All meshes follow Unity left-handed coordinates (+Y up, CW front faces matching Cross(e1, e2)),
    /// clean [0,1] UVs, unit normals, orthonormal tangents, and white RGB vertex color with alpha fade.
    /// </summary>
    public static class VfxMeshBuilders
    {
        private const float TwoPi = Mathf.PI * 2.0f;

        public static VfxMeshBuffer Build(VfxMeshType type, VfxMeshGenerationConfig config = null)
        {
            config ??= new VfxMeshGenerationConfig();
            return type switch
            {
                VfxMeshType.FlameDome => BuildFlameDome(config.flameDome),
                VfxMeshType.TaperedCone => BuildTaperedCone(config.taperedCone),
                VfxMeshType.CylinderBeam => BuildCylinderBeam(config.cylinderBeam),
                VfxMeshType.ArcSlash => BuildArcSlash(config.arcSlash),
                VfxMeshType.ShockwaveRing => BuildShockwaveRing(config.shockwaveRing),
                VfxMeshType.TwistedRibbon => BuildTwistedRibbon(config.twistedRibbon),
                VfxMeshType.IceSpikeCrystal => BuildIceSpikeCrystal(config.iceSpikeCrystal),
                VfxMeshType.HemisphereShield => BuildHemisphereShield(config.hemisphereShield),
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported VfxMeshType.")
            };
        }

        /// <summary>
        /// 1. FlameDome: open-bottom streamlined flame shell/fireball dome.
        /// Origin at bottom center (y=0), extends along +Y to height.
        /// UV: U wraps seamlessly [0,1] around circumference, V runs bottom->top [0,1].
        /// Vertex alpha fades softly at bottom and top edges for scrolling dissolve shaders.
        /// </summary>
        public static VfxMeshBuffer BuildFlameDome(FlameDomeParams p = null)
        {
            p ??= new FlameDomeParams();
            int radialSegs = Mathf.Max(6, p.radialSegments);
            int heightSegs = Mathf.Max(4, p.heightSegments);
            float radius = Mathf.Max(0.01f, p.radius);
            float height = Mathf.Max(0.05f, p.height);
            float bulge = Mathf.Clamp(p.bulge, 0.5f, 2.0f);
            float bottomOpenRatio = Mathf.Clamp(p.bottomOpenRatio, 0.15f, 1.0f);
            float tipSharpness = Mathf.Clamp(p.tipSharpness, 0.5f, 3.0f);

            var buf = new VfxMeshBuffer("VFX_FlameDome");
            int cols = radialSegs + 1;

            // Evaluate streamlined teardrop/flame profile r(v), y(v) for v in [0, 1]
            float EvalProfileRadius(float v)
            {
                if (v >= 1.0f) return 0.0f;
                float t = Mathf.Clamp01(v);
                // Smooth dome rise from bottomOpenRatio -> bulge peak -> sharp tip at v=1
                float upperDecay = Mathf.Pow(1.0f - t, 1.0f / tipSharpness);
                float body = Mathf.Lerp(bottomOpenRatio, bulge, Mathf.Sin(t * Mathf.PI * 0.65f));
                return radius * body * Mathf.Pow(Mathf.Cos(t * Mathf.PI * 0.5f), 0.35f) * Mathf.Lerp(1.0f, upperDecay, t);
            }

            float EvalProfileY(float v)
            {
                float t = Mathf.Clamp01(v);
                return height * Mathf.Pow(t, 0.92f);
            }

            // Build rings from v = 0 up to ring heightSegs - 1 (non-zero radius)
            for (int row = 0; row < heightSegs; row++)
            {
                float v = (float)row / heightSegs;
                float r = Mathf.Max(1e-4f, EvalProfileRadius(v));
                float y = EvalProfileY(v);

                // Numeric profile derivative for exact smooth normals
                float eps = 1e-3f;
                float v0 = Mathf.Max(0.0f, v - eps);
                float v1 = Mathf.Min(1.0f, v + eps);
                float dr = EvalProfileRadius(v1) - EvalProfileRadius(v0);
                float dy = EvalProfileY(v1) - EvalProfileY(v0);
                Vector2 tangentProfile = new Vector2(dr, dy).normalized;
                // Outward normal in (r, y) plane is (dy, -dr)
                float nr = tangentProfile.y;
                float ny = -tangentProfile.x;

                float alpha = ComputeEndFade(v, p.bottomFade, p.topFade);
                Color colColor = new Color(1f, 1f, 1f, alpha);

                for (int col = 0; col < cols; col++)
                {
                    float u = (float)col / radialSegs;
                    float angle = u * TwoPi;
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    Vector3 pos = new Vector3(r * cosA, y, r * sinA);
                    Vector3 normal = new Vector3(nr * cosA, ny, nr * sinA).normalized;
                    Vector3 tanU = new Vector3(-sinA, 0f, cosA);
                    Vector3 bitanV = new Vector3(tangentProfile.x * cosA, tangentProfile.y, tangentProfile.x * sinA);
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, tanU, bitanV);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), colColor);
                }
            }

            // Side quads between rings
            for (int row = 0; row < heightSegs - 1; row++)
            {
                int rowStart = row * cols;
                int nextRowStart = (row + 1) * cols;
                for (int col = 0; col < radialSegs; col++)
                {
                    int i00 = rowStart + col;
                    int i10 = rowStart + col + 1;
                    int i01 = nextRowStart + col;
                    int i11 = nextRowStart + col + 1;
                    buf.AddQuad(i00, i10, i11, i01);
                }
            }

            // Top cap fan with per-column apex vertices so UVs stay clean and zero degenerate tris exist
            int lastRingStart = (heightSegs - 1) * cols;
            float tipAlpha = ComputeEndFade(1.0f, p.bottomFade, p.topFade);
            Color tipColor = new Color(1f, 1f, 1f, tipAlpha);
            Vector3 apexPos = new Vector3(0f, height, 0f);

            for (int col = 0; col < radialSegs; col++)
            {
                float uMid = (col + 0.5f) / radialSegs;
                float angleMid = uMid * TwoPi;
                Vector3 tanU = new Vector3(-Mathf.Sin(angleMid), 0f, Mathf.Cos(angleMid));
                Vector3 bitanV = new Vector3(-Mathf.Cos(angleMid), 0f, -Mathf.Sin(angleMid));
                Vector4 apexTangent = VfxMeshBuffer.BuildOrthonormalTangent(Vector3.up, tanU, bitanV);

                int apexIdx = buf.AddVertex(apexPos, Vector3.up, apexTangent, new Vector2(uMid, 1.0f), tipColor);
                int i0 = lastRingStart + col;
                int i1 = lastRingStart + col + 1;
                // Cross(apex - i0, i1 - i0) points outward/upward
                buf.AddTriangle(i0, apexIdx, i1);
            }

            return buf;
        }

        /// <summary>
        /// 2. TaperedCone: open-ended tapered jet/comet tail cone along +Y.
        /// Origin at bottom center (y=0), extends to y=length.
        /// UV: U wraps seamlessly [0,1], V stretches cleanly along length [0,1].
        /// </summary>
        public static VfxMeshBuffer BuildTaperedCone(TaperedConeParams p = null)
        {
            p ??= new TaperedConeParams();
            int radialSegs = Mathf.Max(6, p.radialSegments);
            int lengthSegs = Mathf.Max(1, p.lengthSegments);
            float bottomR = Mathf.Max(0.005f, p.bottomRadius);
            float topR = Mathf.Max(0.005f, p.topRadius);
            float length = Mathf.Max(0.05f, p.length);
            float midBulge = p.midBulge;

            var buf = new VfxMeshBuffer("VFX_TaperedCone");
            int cols = radialSegs + 1;

            float EvalRadius(float v)
            {
                float baseR = Mathf.Lerp(bottomR, topR, v);
                float bulgeOffset = midBulge * Mathf.Sin(v * Mathf.PI);
                return Mathf.Max(0.005f, baseR + bulgeOffset);
            }

            for (int row = 0; row <= lengthSegs; row++)
            {
                float v = (float)row / lengthSegs;
                float y = v * length;
                float r = EvalRadius(v);

                float drDv = (topR - bottomR) + midBulge * Mathf.PI * Mathf.Cos(v * Mathf.PI);
                float dyDv = length;
                Vector2 profileTan = new Vector2(drDv, dyDv).normalized;
                float nr = profileTan.y;
                float ny = -profileTan.x;

                float alpha = ComputeEndFade(v, p.bottomFade, p.topFade);
                Color color = new Color(1f, 1f, 1f, alpha);

                for (int col = 0; col < cols; col++)
                {
                    float u = (float)col / radialSegs;
                    float angle = u * TwoPi;
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    Vector3 pos = new Vector3(r * cosA, y, r * sinA);
                    Vector3 normal = new Vector3(nr * cosA, ny, nr * sinA).normalized;
                    Vector3 tanU = new Vector3(-sinA, 0f, cosA);
                    Vector3 bitanV = new Vector3(profileTan.x * cosA, profileTan.y, profileTan.x * sinA);
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, tanU, bitanV);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), color);
                }
            }

            for (int row = 0; row < lengthSegs; row++)
            {
                int r0 = row * cols;
                int r1 = (row + 1) * cols;
                for (int col = 0; col < radialSegs; col++)
                {
                    buf.AddQuad(r0 + col, r0 + col + 1, r1 + col + 1, r1 + col);
                }
            }

            return buf;
        }

        /// <summary>
        /// 3. CylinderBeam: open-ended energy beam / tornado column along +Y.
        /// Configurable top/bottom radii, height, centering, and end alpha fades.
        /// </summary>
        public static VfxMeshBuffer BuildCylinderBeam(CylinderBeamParams p = null)
        {
            p ??= new CylinderBeamParams();
            int radialSegs = Mathf.Max(6, p.radialSegments);
            int heightSegs = Mathf.Max(1, p.heightSegments);
            float bottomR = Mathf.Max(0.005f, p.bottomRadius);
            float topR = Mathf.Max(0.005f, p.topRadius);
            float height = Mathf.Max(0.05f, p.height);
            float yOffset = p.centered ? -0.5f * height : 0.0f;

            var buf = new VfxMeshBuffer("VFX_CylinderBeam");
            int cols = radialSegs + 1;

            Vector2 profileTan = new Vector2(topR - bottomR, height).normalized;
            float nr = profileTan.y;
            float ny = -profileTan.x;

            for (int row = 0; row <= heightSegs; row++)
            {
                float v = (float)row / heightSegs;
                float y = yOffset + v * height;
                float r = Mathf.Lerp(bottomR, topR, v);
                float alpha = ComputeEndFade(v, p.bottomFade, p.topFade);
                Color color = new Color(1f, 1f, 1f, alpha);

                for (int col = 0; col < cols; col++)
                {
                    float u = (float)col / radialSegs;
                    float angle = u * TwoPi;
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    Vector3 pos = new Vector3(r * cosA, y, r * sinA);
                    Vector3 normal = new Vector3(nr * cosA, ny, nr * sinA).normalized;
                    Vector3 tanU = new Vector3(-sinA, 0f, cosA);
                    Vector3 bitanV = new Vector3(profileTan.x * cosA, profileTan.y, profileTan.x * sinA);
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, tanU, bitanV);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), color);
                }
            }

            for (int row = 0; row < heightSegs; row++)
            {
                int r0 = row * cols;
                int r1 = (row + 1) * cols;
                for (int col = 0; col < radialSegs; col++)
                {
                    buf.AddQuad(r0 + col, r0 + col + 1, r1 + col + 1, r1 + col);
                }
            }

            return buf;
        }

        /// <summary>
        /// 4. ArcSlash: curved weapon slash ribbon in XZ plane centered around +Y axis.
        /// Configurable sweep angle (e.g. 180/220/240 deg), inner/outer radius, outer edge cup/lift,
        /// and smooth head/tail vertex alpha fade.
        /// UV: U along sweep direction (tail->head), V from inner edge (0) to outer blade edge (1).
        /// </summary>
        public static VfxMeshBuffer BuildArcSlash(ArcSlashParams p = null)
        {
            p ??= new ArcSlashParams();
            int arcSegs = Mathf.Max(4, p.arcSegments);
            int radSegs = Mathf.Max(1, p.radialSegments);
            float arcRad = Mathf.Clamp(p.arcAngleDegrees, 15f, 360f) * Mathf.Deg2Rad;
            float innerR = Mathf.Max(0.01f, p.innerRadius);
            float outerR = Mathf.Max(innerR + 0.02f, p.outerRadius);
            float outerLift = p.outerEdgeLift;
            float midArch = p.midArchHeight;

            var buf = new VfxMeshBuffer("VFX_ArcSlash");
            int radCols = radSegs + 1;
            float startAngle = -0.5f * arcRad;

            for (int a = 0; a <= arcSegs; a++)
            {
                float u = (float)a / arcSegs;
                float angle = startAngle + u * arcRad;
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                float alphaU = ComputeEndFade(u, p.tailFade, p.headFade);

                for (int rIdx = 0; rIdx <= radSegs; rIdx++)
                {
                    float v = (float)rIdx / radSegs;
                    float r = Mathf.Lerp(innerR, outerR, v);
                    float y = outerLift * v * v + midArch * Mathf.Sin(v * Mathf.PI);

                    Vector3 pos = new Vector3(r * cosA, y, r * sinA);

                    // Analytic derivatives: dP/du along arc, dP/dv radially outward
                    Vector3 dPdu = new Vector3(-r * sinA * arcRad, 0f, r * cosA * arcRad);
                    float dyDv = 2.0f * outerLift * v + midArch * Mathf.PI * Mathf.Cos(v * Mathf.PI);
                    Vector3 dPdv = new Vector3((outerR - innerR) * cosA, dyDv, (outerR - innerR) * sinA);

                    // Cross(dPdu, dPdv) points upward (+Y)
                    Vector3 normal = Vector3.Cross(dPdu, dPdv).normalized;
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, dPdu, dPdv);

                    float alphaV = p.innerEdgeFade > 1e-4f
                        ? SmoothStep01(v / p.innerEdgeFade)
                        : 1.0f;
                    Color color = new Color(1f, 1f, 1f, alphaU * alphaV);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), color);
                }
            }

            // Winding: Cross(p10 - p00, p11 - p00) = Cross(dPdu, dPdu + dPdv) = Cross(dPdu, dPdv) => +Y
            for (int a = 0; a < arcSegs; a++)
            {
                int row0 = a * radCols;
                int row1 = (a + 1) * radCols;
                for (int rIdx = 0; rIdx < radSegs; rIdx++)
                {
                    int i00 = row0 + rIdx;
                    int i10 = row1 + rIdx;
                    int i11 = row1 + rIdx + 1;
                    int i01 = row0 + rIdx + 1;
                    buf.AddTriangle(i00, i10, i11);
                    buf.AddTriangle(i00, i11, i01);
                }
            }

            return buf;
        }

        /// <summary>
        /// 5. ShockwaveRing: 360-degree seamless ring in XZ plane with optional outer cup/arch.
        /// UV: U wraps seamlessly [0,1] around ring, V runs inner->outer [0,1].
        /// Vertex alpha fades softly at inner and outer edges.
        /// </summary>
        public static VfxMeshBuffer BuildShockwaveRing(ShockwaveRingParams p = null)
        {
            p ??= new ShockwaveRingParams();
            int radialSegs = Mathf.Max(8, p.radialSegments);
            int ringSegs = Mathf.Max(1, p.ringSegments);
            float innerR = Mathf.Max(0.01f, p.innerRadius);
            float outerR = Mathf.Max(innerR + 0.02f, p.outerRadius);
            float outerLift = p.outerLift;
            float archHeight = p.archHeight;

            var buf = new VfxMeshBuffer("VFX_ShockwaveRing");
            int cols = radialSegs + 1;

            for (int ring = 0; ring <= ringSegs; ring++)
            {
                float v = (float)ring / ringSegs;
                float r = Mathf.Lerp(innerR, outerR, v);
                float y = outerLift * v * v + archHeight * Mathf.Sin(v * Mathf.PI);
                float dyDv = 2.0f * outerLift * v + archHeight * Mathf.PI * Mathf.Cos(v * Mathf.PI);
                float drDv = outerR - innerR;

                float alpha = ComputeEndFade(v, p.innerFade, p.outerFade);
                Color color = new Color(1f, 1f, 1f, alpha);

                for (int col = 0; col < cols; col++)
                {
                    float u = (float)col / radialSegs;
                    float angle = u * TwoPi;
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    Vector3 pos = new Vector3(r * cosA, y, r * sinA);
                    Vector3 dPdu = new Vector3(-r * sinA * TwoPi, 0f, r * cosA * TwoPi);
                    Vector3 dPdv = new Vector3(drDv * cosA, dyDv, drDv * sinA);
                    Vector3 normal = Vector3.Cross(dPdu, dPdv).normalized;
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, dPdu, dPdv);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), color);
                }
            }

            // Cross(p10 - p00, p11 - p00) = Cross(dPdu, dPdv) => +Y outward/upward
            for (int ring = 0; ring < ringSegs; ring++)
            {
                int r0 = ring * cols;
                int r1 = (ring + 1) * cols;
                for (int col = 0; col < radialSegs; col++)
                {
                    int i00 = r0 + col;
                    int i10 = r0 + col + 1;
                    int i11 = r1 + col + 1;
                    int i01 = r1 + col;
                    buf.AddTriangle(i00, i10, i11);
                    buf.AddTriangle(i00, i11, i01);
                }
            }

            return buf;
        }

        /// <summary>
        /// 6. TwistedRibbon: helical twisting energy ribbon ascending around +Y axis.
        /// Uses a continuous radial reference frame (twist-controlled, never flips at inflection points).
        /// UV: U along ribbon length [0,1], V across ribbon width [0,1].
        /// </summary>
        public static VfxMeshBuffer BuildTwistedRibbon(TwistedRibbonParams p = null)
        {
            p ??= new TwistedRibbonParams();
            int lenSegs = Mathf.Max(8, p.lengthSegments);
            int widSegs = Mathf.Max(1, p.widthSegments);
            float height = Mathf.Max(0.1f, p.height);
            float bottomR = Mathf.Max(0.02f, p.bottomRadius);
            float topR = Mathf.Max(0.02f, p.topRadius);
            float turns = Mathf.Max(0.25f, p.turns);
            float width = Mathf.Max(0.01f, p.ribbonWidth);
            float twistRadTotal = p.ribbonTwistDegrees * Mathf.Deg2Rad;

            var buf = new VfxMeshBuffer("VFX_TwistedRibbon");
            int widCols = widSegs + 1;

            Vector3 EvalSpine(float u)
            {
                float r = Mathf.Lerp(bottomR, topR, u);
                float angle = u * turns * TwoPi;
                return new Vector3(r * Mathf.Cos(angle), u * height, r * Mathf.Sin(angle));
            }

            for (int s = 0; s <= lenSegs; s++)
            {
                float u = (float)s / lenSegs;
                Vector3 center = EvalSpine(u);

                float eps = 1e-3f;
                Vector3 pPrev = EvalSpine(Mathf.Max(0f, u - eps));
                Vector3 pNext = EvalSpine(Mathf.Min(1f, u + eps));
                Vector3 spineTangent = (pNext - pPrev).normalized;

                // Continuous outward radial reference orthogonalized against spineTangent
                float angle = u * turns * TwoPi;
                Vector3 radialOut = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 baseNormal = (radialOut - spineTangent * Vector3.Dot(radialOut, spineTangent));
                if (baseNormal.sqrMagnitude < 1e-6f)
                {
                    baseNormal = Vector3.Cross(spineTangent, Vector3.up);
                }
                baseNormal.Normalize();
                Vector3 baseBinormal = Vector3.Cross(spineTangent, baseNormal).normalized;

                float twist = u * twistRadTotal;
                float cosT = Mathf.Cos(twist);
                float sinT = Mathf.Sin(twist);

                // Width spans along ribbonAcross; surface normal is orthogonal to spineTangent and ribbonAcross
                Vector3 ribbonAcross = (baseBinormal * cosT + baseNormal * sinT).normalized;
                Vector3 surfaceNormal = Vector3.Cross(ribbonAcross, spineTangent).normalized;

                // Subtle width taper at very tips for graceful silhouette while keeping non-degenerate quads
                float tipScale = Mathf.Lerp(0.35f, 1.0f, ComputeEndFade(u, 0.08f, 0.08f));
                float halfW = 0.5f * width * tipScale;
                float alphaU = ComputeEndFade(u, p.startFade, p.endFade);

                for (int w = 0; w <= widSegs; w++)
                {
                    float v = (float)w / widSegs;
                    float offset = (v - 0.5f) * 2.0f * halfW;
                    Vector3 pos = center + ribbonAcross * offset;

                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(surfaceNormal, spineTangent, ribbonAcross);
                    float alphaV = ComputeEndFade(v, p.edgeFade, p.edgeFade);
                    Color color = new Color(1f, 1f, 1f, alphaU * alphaV);

                    buf.AddVertex(pos, surfaceNormal, tangent, new Vector2(u, v), color);
                }
            }

            // dU = spineTangent, dV = ribbonAcross; surfaceNormal = Cross(ribbonAcross, spineTangent) = Cross(dV, dU)
            for (int s = 0; s < lenSegs; s++)
            {
                int r0 = s * widCols;
                int r1 = (s + 1) * widCols;
                for (int w = 0; w < widSegs; w++)
                {
                    int i00 = r0 + w;
                    int i10 = r1 + w;
                    int i11 = r1 + w + 1;
                    int i01 = r0 + w + 1;
                    // Cross(p01 - p00, p11 - p00) = Cross(dV, dU + dV) = Cross(dV, dU) = surfaceNormal
                    buf.AddTriangle(i00, i01, i11);
                    buf.AddTriangle(i00, i11, i10);
                }
            }

            return buf;
        }

        /// <summary>
        /// 7. IceSpikeCrystal: irregular faceted hard-edge crystal spike along +Y.
        /// Deterministic seeded jitter, flat-shaded per-facet vertices/normals, sharp apex, optional capped base.
        /// UV: U wraps around facets [0,1], V runs base->tip [0,1].
        /// </summary>
        public static VfxMeshBuffer BuildIceSpikeCrystal(IceSpikeCrystalParams p = null)
        {
            p ??= new IceSpikeCrystalParams();
            int sides = Mathf.Max(3, p.sides);
            int tiers = Mathf.Max(1, p.tiers);
            float baseRadius = Mathf.Max(0.02f, p.baseRadius);
            float height = Mathf.Max(0.1f, p.height);
            float irregularity = Mathf.Clamp(p.irregularity, 0.0f, 0.45f);
            float tipTaper = Mathf.Clamp(p.tipTaper, 0.1f, 0.8f);

            var rng = new System.Random(p.seed);
            var buf = new VfxMeshBuffer("VFX_IceSpikeCrystal");

            // Precompute ring vertices [tier][side]
            var rings = new Vector3[tiers + 1][];
            var tierV = new float[tiers + 1];

            for (int t = 0; t <= tiers; t++)
            {
                float frac = (float)t / tiers;
                // Keep top tier slightly below apex so tip forms a sharp crystal point
                float v = t == 0 ? 0.0f : Mathf.Lerp(0.0f, 1.0f - tipTaper, frac);
                tierV[t] = v;

                // Slight outward bulge near lower-mid crystal, then taper toward tip
                float profileScale = t == 0
                    ? 1.0f
                    : Mathf.Lerp(1.08f, 0.48f, frac);

                rings[t] = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float baseAngle = ((float)s / sides) * TwoPi;
                    float angleJitter = ((float)rng.NextDouble() * 2f - 1f) * (TwoPi / sides) * 0.22f * irregularity;
                    float radJitter = 1.0f + ((float)rng.NextDouble() * 2f - 1f) * irregularity;
                    float yJitter = t == 0
                        ? 0.0f
                        : ((float)rng.NextDouble() * 2f - 1f) * (height / (tiers + 1)) * 0.35f * irregularity;

                    float r = Mathf.Max(0.01f, baseRadius * profileScale * radJitter);
                    float y = Mathf.Clamp(v * height + yJitter, t == 0 ? 0f : 0.02f * height, height * 0.92f);
                    float a = baseAngle + angleJitter;

                    rings[t][s] = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                }
            }

            // Sharp slightly off-axis apex for natural crystal silhouette
            float apexOffX = ((float)rng.NextDouble() * 2f - 1f) * baseRadius * 0.18f * irregularity;
            float apexOffZ = ((float)rng.NextDouble() * 2f - 1f) * baseRadius * 0.18f * irregularity;
            Vector3 apex = new Vector3(apexOffX, height, apexOffZ);

            // Helper to emit a flat-shaded triangle with guaranteed outward normal
            void AddFlatTriangle(
                Vector3 p0, Vector2 uv0, float a0,
                Vector3 p1, Vector2 uv1, float a1,
                Vector3 p2, Vector2 uv2, float a2,
                Vector3 expectedOutward)
            {
                Vector3 e1 = p1 - p0;
                Vector3 e2 = p2 - p0;
                Vector3 n = Vector3.Cross(e1, e2);
                if (Vector3.Dot(n, expectedOutward) < 0f)
                {
                    // Swap winding to match expected outward orientation
                    (p1, p2) = (p2, p1);
                    (uv1, uv2) = (uv2, uv1);
                    (a1, a2) = (a2, a1);
                    e1 = p1 - p0;
                    e2 = p2 - p0;
                    n = Vector3.Cross(e1, e2);
                }

                n = n.sqrMagnitude > 1e-12f ? n.normalized : expectedOutward.normalized;

                // Compute UV-aligned tangent for this facet
                Vector2 duv1 = uv1 - uv0;
                Vector2 duv2 = uv2 - uv0;
                float denom = duv1.x * duv2.y - duv2.x * duv1.y;
                Vector3 tanDir;
                Vector3 bitanDir;
                if (Mathf.Abs(denom) > 1e-8f)
                {
                    float inv = 1.0f / denom;
                    tanDir = (e1 * duv2.y - e2 * duv1.y) * inv;
                    bitanDir = (e2 * duv1.x - e1 * duv2.x) * inv;
                }
                else
                {
                    tanDir = e1;
                    bitanDir = e2;
                }

                Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(n, tanDir, bitanDir);

                int idx0 = buf.AddVertex(p0, n, tangent, uv0, new Color(1f, 1f, 1f, a0));
                int idx1 = buf.AddVertex(p1, n, tangent, uv1, new Color(1f, 1f, 1f, a1));
                int idx2 = buf.AddVertex(p2, n, tangent, uv2, new Color(1f, 1f, 1f, a2));
                buf.AddTriangle(idx0, idx1, idx2);
            }

            // Side facets between tiers (split into 2 crisp faceted triangles per quad)
            for (int t = 0; t < tiers; t++)
            {
                float v0 = tierV[t];
                float v1 = tierV[t + 1];
                float alpha0 = ComputeBottomFade(v0, p.bottomFade);
                float alpha1 = ComputeBottomFade(v1, p.bottomFade);

                for (int s = 0; s < sides; s++)
                {
                    int sNext = (s + 1) % sides;
                    float u0 = (float)s / sides;
                    float u1 = (float)(s + 1) / sides;

                    Vector3 p00 = rings[t][s];
                    Vector3 p10 = rings[t][sNext];
                    Vector3 p01 = rings[t + 1][s];
                    Vector3 p11 = rings[t + 1][sNext];

                    Vector3 centroid = (p00 + p10 + p01 + p11) * 0.25f;
                    Vector3 outward = new Vector3(centroid.x, 0f, centroid.z);
                    if (outward.sqrMagnitude < 1e-6f) outward = Vector3.forward;

                    AddFlatTriangle(
                        p00, new Vector2(u0, v0), alpha0,
                        p01, new Vector2(u0, v1), alpha1,
                        p11, new Vector2(u1, v1), alpha1,
                        outward);

                    AddFlatTriangle(
                        p00, new Vector2(u0, v0), alpha0,
                        p11, new Vector2(u1, v1), alpha1,
                        p10, new Vector2(u1, v0), alpha0,
                        outward);
                }
            }

            // Sharp top pyramid facets
            float topTierV = tierV[tiers];
            float topTierAlpha = ComputeBottomFade(topTierV, p.bottomFade);
            for (int s = 0; s < sides; s++)
            {
                int sNext = (s + 1) % sides;
                float u0 = (float)s / sides;
                float u1 = (float)(s + 1) / sides;
                float uMid = 0.5f * (u0 + u1);

                Vector3 p0 = rings[tiers][s];
                Vector3 p1 = rings[tiers][sNext];
                Vector3 centroid = (p0 + p1 + apex) / 3.0f;
                Vector3 outward = new Vector3(centroid.x, 0.35f * baseRadius, centroid.z);

                AddFlatTriangle(
                    p0, new Vector2(u0, topTierV), topTierAlpha,
                    apex, new Vector2(uMid, 1.0f), 1.0f,
                    p1, new Vector2(u1, topTierV), topTierAlpha,
                    outward);
            }

            // Optional flat bottom cap
            if (p.capBottom)
            {
                Vector3 baseCenter = Vector3.zero;
                float baseAlpha = ComputeBottomFade(0.0f, p.bottomFade);
                Vector2 centerUv = new Vector2(0.5f, 0.5f);
                float maxR = baseRadius * (1.0f + irregularity);

                for (int s = 0; s < sides; s++)
                {
                    int sNext = (s + 1) % sides;
                    Vector3 p0 = rings[0][s];
                    Vector3 p1 = rings[0][sNext];

                    Vector2 uv0 = new Vector2(
                        Mathf.Clamp01(0.5f + p0.x / (2.0f * maxR)),
                        Mathf.Clamp01(0.5f + p0.z / (2.0f * maxR)));
                    Vector2 uv1 = new Vector2(
                        Mathf.Clamp01(0.5f + p1.x / (2.0f * maxR)),
                        Mathf.Clamp01(0.5f + p1.z / (2.0f * maxR)));

                    AddFlatTriangle(
                        baseCenter, centerUv, baseAlpha,
                        p0, uv0, baseAlpha,
                        p1, uv1, baseAlpha,
                        Vector3.down);
                }
            }

            return buf;
        }

        /// <summary>
        /// 8. HemisphereShield: energy shield dome over XZ plane (y in [0, radius]).
        /// Supports Spherical (latitude angle V) or Cylindrical (height y/r V) UV projection,
        /// seamless U wrap, zero degenerate pole tris, and bottom-rim vertex alpha fade.
        /// </summary>
        public static VfxMeshBuffer BuildHemisphereShield(HemisphereShieldParams p = null)
        {
            p ??= new HemisphereShieldParams();
            int lonSegs = Mathf.Max(8, p.longitudeSegments);
            int latSegs = Mathf.Max(3, p.latitudeSegments);
            float radius = Mathf.Max(0.02f, p.radius);

            var buf = new VfxMeshBuffer("VFX_HemisphereShield");
            int cols = lonSegs + 1;

            // Rings from equator (lat=0, phi=0) up to lat = latSegs - 1 (just below north pole)
            for (int lat = 0; lat < latSegs; lat++)
            {
                float latFrac = (float)lat / latSegs;
                float phi = latFrac * (Mathf.PI * 0.5f); // 0 at equator -> pi/2 at pole
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);

                float v = p.uvMode == HemisphereUvMode.Cylindrical ? sinPhi : latFrac;
                float alpha = ComputeBottomFade(v, p.bottomFade);
                Color color = new Color(1f, 1f, 1f, alpha);

                for (int lon = 0; lon < cols; lon++)
                {
                    float u = (float)lon / lonSegs;
                    float theta = u * TwoPi;
                    float cosT = Mathf.Cos(theta);
                    float sinT = Mathf.Sin(theta);

                    Vector3 normal = new Vector3(cosPhi * cosT, sinPhi, cosPhi * sinT).normalized;
                    Vector3 pos = normal * radius;
                    Vector3 tanU = new Vector3(-sinT, 0f, cosT);
                    Vector3 bitanV = new Vector3(-sinPhi * cosT, cosPhi, -sinPhi * sinT);
                    Vector4 tangent = VfxMeshBuffer.BuildOrthonormalTangent(normal, tanU, bitanV);

                    buf.AddVertex(pos, normal, tangent, new Vector2(u, v), color);
                }
            }

            for (int lat = 0; lat < latSegs - 1; lat++)
            {
                int r0 = lat * cols;
                int r1 = (lat + 1) * cols;
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    buf.AddQuad(r0 + lon, r0 + lon + 1, r1 + lon + 1, r1 + lon);
                }
            }

            // North pole triangle fan (per-column pole vertex for clean UVs and valid tangents)
            int lastRingStart = (latSegs - 1) * cols;
            Vector3 polePos = new Vector3(0f, radius, 0f);
            Color poleColor = new Color(1f, 1f, 1f, ComputeBottomFade(1.0f, p.bottomFade));

            for (int lon = 0; lon < lonSegs; lon++)
            {
                float uMid = (lon + 0.5f) / lonSegs;
                float thetaMid = uMid * TwoPi;
                Vector3 tanU = new Vector3(-Mathf.Sin(thetaMid), 0f, Mathf.Cos(thetaMid));
                Vector3 bitanV = new Vector3(-Mathf.Cos(thetaMid), 0f, -Mathf.Sin(thetaMid));
                Vector4 poleTangent = VfxMeshBuffer.BuildOrthonormalTangent(Vector3.up, tanU, bitanV);

                int poleIdx = buf.AddVertex(polePos, Vector3.up, poleTangent, new Vector2(uMid, 1.0f), poleColor);
                int i0 = lastRingStart + lon;
                int i1 = lastRingStart + lon + 1;
                buf.AddTriangle(i0, poleIdx, i1);
            }

            return buf;
        }

        private static float ComputeBottomFade(float t, float bottomFade)
        {
            if (bottomFade <= 1e-4f) return 1.0f;
            return SmoothStep01(t / bottomFade);
        }

        private static float ComputeEndFade(float t, float startFade, float endFade)
        {
            float a = 1.0f;
            if (startFade > 1e-4f && t < startFade)
            {
                a *= SmoothStep01(t / startFade);
            }

            if (endFade > 1e-4f && t > 1.0f - endFade)
            {
                a *= SmoothStep01((1.0f - t) / endFade);
            }

            return Mathf.Clamp01(a);
        }

        private static float SmoothStep01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3.0f - 2.0f * t);
        }
    }
}
