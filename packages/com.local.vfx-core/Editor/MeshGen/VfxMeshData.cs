using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Editor.MeshGen
{
    public enum VfxMeshType
    {
        FlameDome = 0,
        TaperedCone = 1,
        CylinderBeam = 2,
        ArcSlash = 3,
        ShockwaveRing = 4,
        TwistedRibbon = 5,
        IceSpikeCrystal = 6,
        HemisphereShield = 7
    }

    public enum HemisphereUvMode
    {
        Spherical = 0,
        Cylindrical = 1
    }

    [Serializable]
    public sealed class FlameDomeParams
    {
        public int radialSegments = 32;
        public int heightSegments = 18;
        public float radius = 0.5f;
        public float height = 1.25f;
        public float bulge = 1.15f;
        public float bottomOpenRatio = 0.72f;
        public float tipSharpness = 1.35f;
        public float bottomFade = 0.20f;
        public float topFade = 0.15f;
    }

    [Serializable]
    public sealed class TaperedConeParams
    {
        public int radialSegments = 32;
        public int lengthSegments = 12;
        public float bottomRadius = 0.50f;
        public float topRadius = 0.10f;
        public float length = 2.0f;
        public float midBulge = 0.0f;
        public float bottomFade = 0.15f;
        public float topFade = 0.25f;
    }

    [Serializable]
    public sealed class CylinderBeamParams
    {
        public int radialSegments = 32;
        public int heightSegments = 12;
        public float bottomRadius = 0.40f;
        public float topRadius = 0.40f;
        public float height = 3.0f;
        public bool centered = false;
        public float bottomFade = 0.12f;
        public float topFade = 0.12f;
    }

    [Serializable]
    public sealed class ArcSlashParams
    {
        public int arcSegments = 36;
        public int radialSegments = 4;
        public float arcAngleDegrees = 220f;
        public float innerRadius = 0.48f;
        public float outerRadius = 1.20f;
        public float outerEdgeLift = 0.16f;
        public float midArchHeight = 0.06f;
        public float tailFade = 0.25f;
        public float headFade = 0.18f;
        public float innerEdgeFade = 0.15f;
    }

    [Serializable]
    public sealed class ShockwaveRingParams
    {
        public int radialSegments = 48;
        public int ringSegments = 6;
        public float innerRadius = 0.35f;
        public float outerRadius = 1.00f;
        public float outerLift = 0.14f;
        public float archHeight = 0.07f;
        public float innerFade = 0.22f;
        public float outerFade = 0.22f;
    }

    [Serializable]
    public sealed class TwistedRibbonParams
    {
        public int lengthSegments = 64;
        public int widthSegments = 3;
        public float height = 2.20f;
        public float bottomRadius = 0.55f;
        public float topRadius = 0.22f;
        public float turns = 2.0f;
        public float ribbonWidth = 0.22f;
        public float ribbonTwistDegrees = 180f;
        public float startFade = 0.15f;
        public float endFade = 0.15f;
        public float edgeFade = 0.15f;
    }

    [Serializable]
    public sealed class IceSpikeCrystalParams
    {
        public int sides = 6;
        public int tiers = 3;
        public float baseRadius = 0.34f;
        public float height = 1.60f;
        public float irregularity = 0.22f;
        public float tipTaper = 0.32f;
        public int seed = 1337;
        public bool capBottom = true;
        public float bottomFade = 0.18f;
    }

    [Serializable]
    public sealed class HemisphereShieldParams
    {
        public int longitudeSegments = 36;
        public int latitudeSegments = 16;
        public float radius = 1.0f;
        public HemisphereUvMode uvMode = HemisphereUvMode.Spherical;
        public float bottomFade = 0.18f;
    }

    [Serializable]
    public sealed class VfxMeshGenerationConfig
    {
        public FlameDomeParams flameDome = new FlameDomeParams();
        public TaperedConeParams taperedCone = new TaperedConeParams();
        public CylinderBeamParams cylinderBeam = new CylinderBeamParams();
        public ArcSlashParams arcSlash = new ArcSlashParams();
        public ShockwaveRingParams shockwaveRing = new ShockwaveRingParams();
        public TwistedRibbonParams twistedRibbon = new TwistedRibbonParams();
        public IceSpikeCrystalParams iceSpikeCrystal = new IceSpikeCrystalParams();
        public HemisphereShieldParams hemisphereShield = new HemisphereShieldParams();
    }

    public sealed class VfxMeshValidationResult
    {
        public bool IsValid => Errors.Count == 0;
        public List<string> Errors { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
        public int VertexCount { get; set; }
        public int TriangleCount { get; set; }
        public Vector3 BoundsMin { get; set; }
        public Vector3 BoundsMax { get; set; }
        public Vector2 UvMin { get; set; }
        public Vector2 UvMax { get; set; }
    }

    /// <summary>
    /// Pure C# mesh geometry container supporting deterministic construction,
    /// tangent generation, strict geometric self-validation, and conversion to UnityEngine.Mesh.
    /// </summary>
    public sealed class VfxMeshBuffer
    {
        public string Name { get; }
        public List<Vector3> Vertices { get; } = new List<Vector3>();
        public List<Vector3> Normals { get; } = new List<Vector3>();
        public List<Vector4> Tangents { get; } = new List<Vector4>();
        public List<Vector2> Uvs { get; } = new List<Vector2>();
        public List<Color> Colors { get; } = new List<Color>();
        public List<int> Triangles { get; } = new List<int>();

        public VfxMeshBuffer(string name)
        {
            Name = string.IsNullOrEmpty(name) ? "VfxMesh" : name;
        }

        public int AddVertex(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv, Color color)
        {
            int index = Vertices.Count;
            Vertices.Add(position);
            Normals.Add(normal);
            Tangents.Add(tangent);
            Uvs.Add(uv);
            Colors.Add(color);
            return index;
        }

        public void AddTriangle(int i0, int i1, int i2)
        {
            Triangles.Add(i0);
            Triangles.Add(i1);
            Triangles.Add(i2);
        }

        public void AddQuad(int i00, int i10, int i11, int i01)
        {
            Triangles.Add(i00);
            Triangles.Add(i01);
            Triangles.Add(i11);
            Triangles.Add(i00);
            Triangles.Add(i11);
            Triangles.Add(i10);
        }

        /// <summary>
        /// Computes area-weighted smooth normals and UV-aligned orthonormal tangents
        /// when analytic frames are not directly provided.
        /// </summary>
        public void RecalculateSmoothNormalsAndTangents()
        {
            int vCount = Vertices.Count;
            var accNormals = new Vector3[vCount];
            var tan1 = new Vector3[vCount];
            var tan2 = new Vector3[vCount];

            for (int t = 0; t + 2 < Triangles.Count; t += 3)
            {
                int i0 = Triangles[t];
                int i1 = Triangles[t + 1];
                int i2 = Triangles[t + 2];

                Vector3 p0 = Vertices[i0];
                Vector3 p1 = Vertices[i1];
                Vector3 p2 = Vertices[i2];

                Vector3 e1 = p1 - p0;
                Vector3 e2 = p2 - p0;
                Vector3 faceNormal = Vector3.Cross(e1, e2);

                accNormals[i0] += faceNormal;
                accNormals[i1] += faceNormal;
                accNormals[i2] += faceNormal;

                Vector2 w0 = Uvs[i0];
                Vector2 w1 = Uvs[i1];
                Vector2 w2 = Uvs[i2];

                float x1 = e1.x, y1 = e1.y, z1 = e1.z;
                float x2 = e2.x, y2 = e2.y, z2 = e2.z;
                float s1 = w1.x - w0.x, t1 = w1.y - w0.y;
                float s2 = w2.x - w0.x, t2 = w2.y - w0.y;

                float denom = s1 * t2 - s2 * t1;
                if (Mathf.Abs(denom) > 1e-8f)
                {
                    float r = 1.0f / denom;
                    Vector3 sdir = new Vector3(
                        (t2 * x1 - t1 * x2) * r,
                        (t2 * y1 - t1 * y2) * r,
                        (t2 * z1 - t1 * z2) * r);
                    Vector3 tdir = new Vector3(
                        (s1 * x2 - s2 * x1) * r,
                        (s1 * y2 - s2 * y1) * r,
                        (s1 * z2 - s2 * z1) * r);

                    tan1[i0] += sdir;
                    tan1[i1] += sdir;
                    tan1[i2] += sdir;
                    tan2[i0] += tdir;
                    tan2[i1] += tdir;
                    tan2[i2] += tdir;
                }
            }

            for (int i = 0; i < vCount; i++)
            {
                Vector3 n = accNormals[i];
                if (n.sqrMagnitude < 1e-12f)
                {
                    n = Normals[i].sqrMagnitude > 1e-12f ? Normals[i].normalized : Vector3.up;
                }
                else
                {
                    n.Normalize();
                }

                Normals[i] = n;
                Tangents[i] = BuildOrthonormalTangent(n, tan1[i], tan2[i]);
            }
        }

        /// <summary>
        /// Ensures every vertex tangent is orthonormal to its normal with valid handedness (+1 or -1).
        /// </summary>
        public static Vector4 BuildOrthonormalTangent(Vector3 normal, Vector3 tangentDir, Vector3 bitangentHint)
        {
            Vector3 n = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up;
            Vector3 t = tangentDir - n * Vector3.Dot(n, tangentDir);
            if (t.sqrMagnitude < 1e-12f)
            {
                Vector3 fallback = Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right;
                t = Vector3.Cross(fallback, n);
            }

            t.Normalize();
            float handedness = 1.0f;
            if (bitangentHint.sqrMagnitude > 1e-12f)
            {
                handedness = Vector3.Dot(Vector3.Cross(n, t), bitangentHint) < 0.0f ? -1.0f : 1.0f;
            }

            return new Vector4(t.x, t.y, t.z, handedness);
        }

        public VfxMeshValidationResult Validate(float minUv = -0.001f, float maxUv = 1.001f)
        {
            var result = new VfxMeshValidationResult
            {
                VertexCount = Vertices.Count,
                TriangleCount = Triangles.Count / 3
            };

            if (Vertices.Count == 0)
            {
                result.Errors.Add("Mesh has zero vertices.");
                return result;
            }

            if (Normals.Count != Vertices.Count)
                result.Errors.Add($"Normals count ({Normals.Count}) does not match vertices count ({Vertices.Count}).");
            if (Tangents.Count != Vertices.Count)
                result.Errors.Add($"Tangents count ({Tangents.Count}) does not match vertices count ({Vertices.Count}).");
            if (Uvs.Count != Vertices.Count)
                result.Errors.Add($"UVs count ({Uvs.Count}) does not match vertices count ({Vertices.Count}).");
            if (Colors.Count != Vertices.Count)
                result.Errors.Add($"Colors count ({Colors.Count}) does not match vertices count ({Vertices.Count}).");

            if (Triangles.Count == 0 || (Triangles.Count % 3) != 0)
            {
                result.Errors.Add($"Invalid triangle index count ({Triangles.Count}); must be non-zero multiple of 3.");
            }

            Vector3 bMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 bMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            Vector2 uMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 uMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            for (int i = 0; i < Vertices.Count; i++)
            {
                Vector3 v = Vertices[i];
                if (!IsFinite(v))
                {
                    result.Errors.Add($"Vertex[{i}] contains NaN or Infinity: {v}");
                    break;
                }

                bMin = Vector3.Min(bMin, v);
                bMax = Vector3.Max(bMax, v);
            }

            for (int i = 0; i < Normals.Count; i++)
            {
                Vector3 n = Normals[i];
                if (!IsFinite(n))
                {
                    result.Errors.Add($"Normal[{i}] contains NaN or Infinity: {n}");
                    break;
                }

                float len = n.magnitude;
                if (Mathf.Abs(len - 1.0f) > 1e-3f)
                {
                    result.Errors.Add($"Normal[{i}] is not unit length (len={len:F6}).");
                    break;
                }
            }

            for (int i = 0; i < Tangents.Count; i++)
            {
                Vector4 tg = Tangents[i];
                if (!IsFinite(tg))
                {
                    result.Errors.Add($"Tangent[{i}] contains NaN or Infinity: {tg}");
                    break;
                }

                float len = new Vector3(tg.x, tg.y, tg.z).magnitude;
                if (Mathf.Abs(len - 1.0f) > 1e-3f)
                {
                    result.Errors.Add($"Tangent[{i}].xyz is not unit length (len={len:F6}).");
                    break;
                }

                if (Mathf.Abs(Mathf.Abs(tg.w) - 1.0f) > 1e-3f)
                {
                    result.Errors.Add($"Tangent[{i}].w must be +1 or -1 (got {tg.w:F4}).");
                    break;
                }
            }

            for (int i = 0; i < Uvs.Count; i++)
            {
                Vector2 uv = Uvs[i];
                if (!IsFinite(uv))
                {
                    result.Errors.Add($"UV[{i}] contains NaN or Infinity: {uv}");
                    break;
                }

                uMin = Vector2.Min(uMin, uv);
                uMax = Vector2.Max(uMax, uv);

                if (uv.x < minUv || uv.x > maxUv || uv.y < minUv || uv.y > maxUv)
                {
                    result.Errors.Add($"UV[{i}] out of expected range [{minUv}, {maxUv}]: {uv}");
                    break;
                }
            }

            for (int i = 0; i < Colors.Count; i++)
            {
                Color c = Colors[i];
                if (!IsFinite(c.r) || !IsFinite(c.g) || !IsFinite(c.b) || !IsFinite(c.a))
                {
                    result.Errors.Add($"Color[{i}] contains NaN or Infinity.");
                    break;
                }
            }

            int degenerateCount = 0;
            for (int t = 0; t + 2 < Triangles.Count; t += 3)
            {
                int i0 = Triangles[t];
                int i1 = Triangles[t + 1];
                int i2 = Triangles[t + 2];

                if (i0 < 0 || i0 >= Vertices.Count ||
                    i1 < 0 || i1 >= Vertices.Count ||
                    i2 < 0 || i2 >= Vertices.Count)
                {
                    result.Errors.Add($"Triangle[{t / 3}] has out-of-range index ({i0}, {i1}, {i2}) for vertexCount={Vertices.Count}.");
                    break;
                }

                if (i0 == i1 || i1 == i2 || i2 == i0)
                {
                    result.Errors.Add($"Triangle[{t / 3}] has duplicate indices ({i0}, {i1}, {i2}).");
                    break;
                }

                Vector3 cross = Vector3.Cross(Vertices[i1] - Vertices[i0], Vertices[i2] - Vertices[i0]);
                if (cross.sqrMagnitude < 1e-14f)
                {
                    degenerateCount++;
                }
            }

            if (degenerateCount > 0)
            {
                result.Warnings.Add($"Detected {degenerateCount} near-zero-area triangles.");
            }

            result.BoundsMin = bMin;
            result.BoundsMax = bMax;
            result.UvMin = uMin;
            result.UvMax = uMax;

            return result;
        }

        public Mesh ToUnityMesh()
        {
            var mesh = new Mesh
            {
                name = Name,
                indexFormat = Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };

            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetTangents(Tangents);
            mesh.SetUVs(0, Uvs);

            // Unity 6 Shuriken CPU mesh particle batcher expects UNorm8x4 (Color32) vertex colors;
            // writing Float32x4 via SetColors(List<Color>) causes corrupted deep-blue color reads.
            var colors32 = new Color32[Colors.Count];
            for (int i = 0; i < Colors.Count; i++)
            {
                colors32[i] = Colors[i];
            }
            mesh.SetColors(colors32);

            mesh.SetTriangles(Triangles, 0, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vector2 v) => IsFinite(v.x) && IsFinite(v.y);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        private static bool IsFinite(Vector4 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z) && IsFinite(v.w);
    }
}
