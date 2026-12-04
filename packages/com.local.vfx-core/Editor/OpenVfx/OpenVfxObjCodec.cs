using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Local.VfxCore.Editor.ParamTool;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Editor.OpenVfx
{
    /// <summary>
    /// Pure C# mesh geometry buffer for zero-dependency Wavefront OBJ encoding/decoding and offline unit tests.
    /// </summary>
    public sealed class OpenVfxObjMeshData
    {
        public string Name { get; set; } = "OpenVfxMesh";
        public List<Vector3> Vertices { get; } = new List<Vector3>();
        public List<Vector2> Uvs { get; } = new List<Vector2>();
        public List<Vector3> Normals { get; } = new List<Vector3>();
        public List<Color32> Colors32 { get; } = new List<Color32>();
        public List<int> Triangles { get; } = new List<int>();

        public int VertexCount => Vertices.Count;
        public int TriangleCount => Triangles.Count / 3;

        public static OpenVfxObjMeshData FromUnityMesh(Mesh mesh, string overrideName = null)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));

            var data = new OpenVfxObjMeshData
            {
                Name = !string.IsNullOrWhiteSpace(overrideName)
                    ? overrideName
                    : (!string.IsNullOrWhiteSpace(mesh.name) ? mesh.name : "OpenVfxMesh")
            };

            mesh.GetVertices(data.Vertices);
            mesh.GetUVs(0, data.Uvs);
            mesh.GetNormals(data.Normals);
            mesh.GetColors(data.Colors32);

            int subMeshCount = Math.Max(1, mesh.subMeshCount);
            for (int s = 0; s < subMeshCount; s++)
            {
                int[] subTris = mesh.GetTriangles(s);
                if (subTris != null && subTris.Length > 0)
                {
                    data.Triangles.AddRange(subTris);
                }
            }

            if (data.Uvs.Count != data.Vertices.Count)
            {
                data.Uvs.Clear();
                for (int i = 0; i < data.Vertices.Count; i++) data.Uvs.Add(Vector2.zero);
            }

            if (data.Normals.Count != data.Vertices.Count)
            {
                OpenVfxObjCodec.ComputeSmoothNormals(data);
            }

            if (data.Colors32.Count != data.Vertices.Count)
            {
                data.Colors32.Clear();
                var white = new Color32(255, 255, 255, 255);
                for (int i = 0; i < data.Vertices.Count; i++) data.Colors32.Add(white);
            }

            return data;
        }

        /// <summary>
        /// Converts into a Unity 6 Mesh with UNorm8 (Color32) vertex colors to guarantee Shuriken CPU batcher compatibility.
        /// </summary>
        public Mesh ToUnityMesh(string overrideName = null)
        {
            var mesh = new Mesh
            {
                name = !string.IsNullOrWhiteSpace(overrideName) ? overrideName : Name,
                indexFormat = Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };

            mesh.SetVertices(Vertices);

            if (Normals.Count == Vertices.Count)
            {
                mesh.SetNormals(Normals);
            }

            if (Uvs.Count == Vertices.Count)
            {
                mesh.SetUVs(0, Uvs);
            }

            // Unity 6 Shuriken iron rule: always write UNorm8x4 Color32 vertex colors (never Float32x4).
            var colors = new Color32[Vertices.Count];
            var white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < Vertices.Count; i++)
            {
                colors[i] = i < Colors32.Count ? Colors32[i] : white;
            }
            mesh.SetColors(colors);

            mesh.SetTriangles(Triangles, 0, true);
            if (Normals.Count != Vertices.Count)
            {
                mesh.RecalculateNormals();
            }
            if (Uvs.Count == Vertices.Count && Triangles.Count >= 3)
            {
                mesh.RecalculateTangents();
            }
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Zero-dependency bidirectional Wavefront OBJ codec handling Unity LHS (lhs_y_up) <-> standard RHS (rhs_y_up)
    /// X-axis reflection and triangle winding reversal while preserving all v / vt / vn data.
    /// </summary>
    public static class OpenVfxObjCodec
    {
        private readonly struct ObjVertexTuple : IEquatable<ObjVertexTuple>
        {
            public readonly int V;
            public readonly int Vt;
            public readonly int Vn;

            public ObjVertexTuple(int v, int vt, int vn)
            {
                V = v;
                Vt = vt;
                Vn = vn;
            }

            public bool Equals(ObjVertexTuple other) => V == other.V && Vt == other.Vt && Vn == other.Vn;
            public override bool Equals(object obj) => obj is ObjVertexTuple other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 31 + V;
                    hash = hash * 31 + Vt;
                    hash = hash * 31 + Vn;
                    return hash;
                }
            }
        }

        /// <summary>
        /// Encodes mesh geometry into standard Wavefront OBJ text.
        /// When convertUnityLhsToRhs is true (default), mirrors X and reverses triangle winding to rhs_y_up.
        /// </summary>
        public static string EncodeObj(OpenVfxObjMeshData data, bool convertUnityLhsToRhs = true)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            bool hasUvs = data.Uvs.Count == data.Vertices.Count && data.Vertices.Count > 0;
            bool hasNormals = data.Normals.Count == data.Vertices.Count && data.Vertices.Count > 0;
            string safeName = OpenVfxSchemaConstants.SanitizeIdentifier(data.Name, "OpenVfxMesh");
            string coordTag = convertUnityLhsToRhs ? OpenVfxSchemaConstants.CoordRhsYUp : OpenVfxSchemaConstants.CoordLhsYUp;

            var sb = new StringBuilder(Math.Max(512, data.Vertices.Count * 48 + data.Triangles.Count * 16));
            sb.Append("# OpenVFX Wavefront OBJ\n");
            sb.Append("# coordSpace: ").Append(coordTag).Append('\n');
            sb.Append("# vertices: ").Append(data.Vertices.Count.ToString(CultureInfo.InvariantCulture))
              .Append(" triangles: ").Append((data.Triangles.Count / 3).ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("o ").Append(safeName).Append('\n');

            for (int i = 0; i < data.Vertices.Count; i++)
            {
                Vector3 p = data.Vertices[i];
                float x = convertUnityLhsToRhs ? -p.x : p.x;
                sb.Append("v ")
                  .Append(DeterministicJson.FormatShortFloat(x)).Append(' ')
                  .Append(DeterministicJson.FormatShortFloat(p.y)).Append(' ')
                  .Append(DeterministicJson.FormatShortFloat(p.z)).Append('\n');
            }

            if (hasUvs)
            {
                for (int i = 0; i < data.Uvs.Count; i++)
                {
                    Vector2 uv = data.Uvs[i];
                    sb.Append("vt ")
                      .Append(DeterministicJson.FormatShortFloat(uv.x)).Append(' ')
                      .Append(DeterministicJson.FormatShortFloat(uv.y)).Append('\n');
                }
            }

            if (hasNormals)
            {
                for (int i = 0; i < data.Normals.Count; i++)
                {
                    Vector3 n = data.Normals[i];
                    if (n.sqrMagnitude > 1e-12f) n.Normalize();
                    float nx = convertUnityLhsToRhs ? -n.x : n.x;
                    sb.Append("vn ")
                      .Append(DeterministicJson.FormatShortFloat(nx)).Append(' ')
                      .Append(DeterministicJson.FormatShortFloat(n.y)).Append(' ')
                      .Append(DeterministicJson.FormatShortFloat(n.z)).Append('\n');
                }
            }

            for (int t = 0; t + 2 < data.Triangles.Count; t += 3)
            {
                int i0 = data.Triangles[t] + 1;
                int i1 = (convertUnityLhsToRhs ? data.Triangles[t + 2] : data.Triangles[t + 1]) + 1;
                int i2 = (convertUnityLhsToRhs ? data.Triangles[t + 1] : data.Triangles[t + 2]) + 1;

                sb.Append("f ");
                AppendFaceVertex(sb, i0, hasUvs, hasNormals);
                sb.Append(' ');
                AppendFaceVertex(sb, i1, hasUvs, hasNormals);
                sb.Append(' ');
                AppendFaceVertex(sb, i2, hasUvs, hasNormals);
                sb.Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>
        /// Decodes Wavefront OBJ text into Unity LHS mesh geometry.
        /// Supports rhs_y_up (default), lhs_y_up, and rhs_z_up coordinate spaces, negative indices, and N-gon fan triangulation.
        /// </summary>
        public static OpenVfxObjMeshData DecodeObj(
            string objText,
            string coordSpace = OpenVfxSchemaConstants.CoordRhsYUp,
            string defaultName = "ImportedMesh")
        {
            if (objText == null) throw new ArgumentNullException(nameof(objText));

            bool isRhsYUp = string.IsNullOrWhiteSpace(coordSpace) ||
                            string.Equals(coordSpace, OpenVfxSchemaConstants.CoordRhsYUp, StringComparison.OrdinalIgnoreCase);
            bool isRhsZUp = string.Equals(coordSpace, OpenVfxSchemaConstants.CoordRhsZUp, StringComparison.OrdinalIgnoreCase);
            bool flipWinding = isRhsYUp;

            var rawPos = new List<Vector3>();
            var rawCol = new List<Color32>();
            var rawUvs = new List<Vector2>();
            var rawNormals = new List<Vector3>();
            bool hasRawVertexColors = false;

            var result = new OpenVfxObjMeshData
            {
                Name = string.IsNullOrWhiteSpace(defaultName) ? "ImportedMesh" : defaultName
            };
            var tupleToIndex = new Dictionary<ObjVertexTuple, int>();
            bool anyNormalReferenced = false;
            var faceCornerBuffer = new List<int>(8);

            using (var reader = new StringReader(objText))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed[0] == '#') continue;

                    string[] parts = SplitWhitespace(trimmed);
                    if (parts.Length == 0) continue;

                    string tag = parts[0];
                    if (tag == "o" || tag == "g")
                    {
                        if (parts.Length >= 2 && result.Vertices.Count == 0)
                        {
                            result.Name = parts[1];
                        }
                    }
                    else if (tag == "v" && parts.Length >= 4)
                    {
                        float x = ParseFloat(parts[1]);
                        float y = ParseFloat(parts[2]);
                        float z = ParseFloat(parts[3]);
                        rawPos.Add(ConvertPointToUnityLhs(x, y, z, isRhsYUp, isRhsZUp));

                        if (parts.Length >= 7)
                        {
                            hasRawVertexColors = true;
                            byte r = FloatToByte(ParseFloat(parts[4]));
                            byte g = FloatToByte(ParseFloat(parts[5]));
                            byte b = FloatToByte(ParseFloat(parts[6]));
                            byte a = parts.Length >= 8 ? FloatToByte(ParseFloat(parts[7])) : (byte)255;
                            rawCol.Add(new Color32(r, g, b, a));
                        }
                        else
                        {
                            rawCol.Add(new Color32(255, 255, 255, 255));
                        }
                    }
                    else if (tag == "vt" && parts.Length >= 3)
                    {
                        float u = ParseFloat(parts[1]);
                        float v = ParseFloat(parts[2]);
                        rawUvs.Add(new Vector2(u, v));
                    }
                    else if (tag == "vn" && parts.Length >= 4)
                    {
                        float nx = ParseFloat(parts[1]);
                        float ny = ParseFloat(parts[2]);
                        float nz = ParseFloat(parts[3]);
                        Vector3 n = ConvertPointToUnityLhs(nx, ny, nz, isRhsYUp, isRhsZUp);
                        if (n.sqrMagnitude > 1e-12f) n.Normalize();
                        rawNormals.Add(n);
                    }
                    else if (tag == "f" && parts.Length >= 4)
                    {
                        faceCornerBuffer.Clear();
                        for (int p = 1; p < parts.Length; p++)
                        {
                            if (!TryParseFaceToken(parts[p], rawPos.Count, rawUvs.Count, rawNormals.Count, out ObjVertexTuple tuple))
                            {
                                continue;
                            }

                            if (!tupleToIndex.TryGetValue(tuple, out int vertIdx))
                            {
                                vertIdx = result.Vertices.Count;
                                tupleToIndex[tuple] = vertIdx;

                                result.Vertices.Add(rawPos[tuple.V]);
                                result.Uvs.Add(tuple.Vt >= 0 ? rawUvs[tuple.Vt] : Vector2.zero);
                                if (tuple.Vn >= 0)
                                {
                                    anyNormalReferenced = true;
                                    result.Normals.Add(rawNormals[tuple.Vn]);
                                }
                                else
                                {
                                    result.Normals.Add(Vector3.up);
                                }
                                result.Colors32.Add(hasRawVertexColors ? rawCol[tuple.V] : new Color32(255, 255, 255, 255));
                            }

                            faceCornerBuffer.Add(vertIdx);
                        }

                        // Fan triangulate convex/planar N-gons
                        for (int k = 1; k + 1 < faceCornerBuffer.Count; k++)
                        {
                            int a = faceCornerBuffer[0];
                            int b = faceCornerBuffer[k];
                            int c = faceCornerBuffer[k + 1];
                            if (flipWinding)
                            {
                                result.Triangles.Add(a);
                                result.Triangles.Add(c);
                                result.Triangles.Add(b);
                            }
                            else
                            {
                                result.Triangles.Add(a);
                                result.Triangles.Add(b);
                                result.Triangles.Add(c);
                            }
                        }
                    }
                }
            }

            if (!anyNormalReferenced && result.Vertices.Count > 0 && result.Triangles.Count >= 3)
            {
                ComputeSmoothNormals(result);
            }

            return result;
        }

        public static string ExportUnityMeshToObj(Mesh mesh, string outputFilePath, bool convertUnityLhsToRhs = true, string overrideName = null)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            if (string.IsNullOrWhiteSpace(outputFilePath)) throw new ArgumentException("Output OBJ file path cannot be empty.", nameof(outputFilePath));

            OpenVfxObjMeshData data = OpenVfxObjMeshData.FromUnityMesh(mesh, overrideName);
            string objText = EncodeObj(data, convertUnityLhsToRhs);

            string dir = Path.GetDirectoryName(outputFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(outputFilePath, objText, new UTF8Encoding(false));
            return objText;
        }

        /// <summary>
        /// Loads an already-imported ModelImporter Mesh asset if available, or decodes the .obj file
        /// and persists a UNorm8-compatible Unity Mesh .asset at targetMeshAssetPath.
        /// </summary>
        public static Mesh LoadOrImportObjMesh(
            string objDiskPath,
            string targetMeshAssetPath,
            string coordSpace = OpenVfxSchemaConstants.CoordRhsYUp,
            string existingUnityObjAssetPath = null)
        {
            // 1. If the .obj is already imported by Unity's ModelImporter, try loading its main Mesh
            if (!string.IsNullOrWhiteSpace(existingUnityObjAssetPath))
            {
                Mesh imported = AssetDatabase.LoadAssetAtPath<Mesh>(existingUnityObjAssetPath);
                if (imported != null)
                {
                    if (string.IsNullOrWhiteSpace(targetMeshAssetPath))
                    {
                        return imported;
                    }
                    // Clone into UNorm8-safe Mesh asset if target path is specified
                    OpenVfxObjMeshData safeCopy = OpenVfxObjMeshData.FromUnityMesh(imported, Path.GetFileNameWithoutExtension(targetMeshAssetPath));
                    return SaveUnityMeshAsset(safeCopy.ToUnityMesh(), targetMeshAssetPath);
                }
            }

            // 2. Direct zero-dependency OBJ decode
            if (string.IsNullOrWhiteSpace(objDiskPath) || !File.Exists(objDiskPath))
            {
                throw new FileNotFoundException($"OBJ mesh file not found: '{objDiskPath}'", objDiskPath);
            }

            string objText = File.ReadAllText(objDiskPath, Encoding.UTF8);
            string meshName = Path.GetFileNameWithoutExtension(objDiskPath);
            OpenVfxObjMeshData decoded = DecodeObj(objText, coordSpace, meshName);
            Mesh unityMesh = decoded.ToUnityMesh(meshName);

            if (!string.IsNullOrWhiteSpace(targetMeshAssetPath))
            {
                return SaveUnityMeshAsset(unityMesh, targetMeshAssetPath);
            }

            return unityMesh;
        }

        /// <summary>
        /// Builds a unit cube [-0.5, 0.5]^3 mesh with UNorm8 vertex colors (used by depth-reconstructed volume decals).
        /// </summary>
        public static OpenVfxObjMeshData CreateUnitCubeData(string name = "OpenVfx_UnitCube")
        {
            var data = new OpenVfxObjMeshData { Name = name };
            Vector3[] faceNormals =
            {
                Vector3.forward, Vector3.back,
                Vector3.right, Vector3.left,
                Vector3.up, Vector3.down
            };
            Vector3[,] faceVerts =
            {
                { new Vector3(-0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f) },
                { new Vector3( 0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f) },
                { new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f,  0.5f,  0.5f) },
                { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f, -0.5f) },
                { new Vector3(-0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f) },
                { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f) }
            };
            Vector2[] faceUvs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            var white = new Color32(255, 255, 255, 255);

            for (int f = 0; f < 6; f++)
            {
                int baseIdx = data.Vertices.Count;
                for (int c = 0; c < 4; c++)
                {
                    data.Vertices.Add(faceVerts[f, c]);
                    data.Normals.Add(faceNormals[f]);
                    data.Uvs.Add(faceUvs[c]);
                    data.Colors32.Add(white);
                }
                // Unity LHS outward clockwise winding (Cross(p1-p0, p2-p0) aligned with faceNormal)
                data.Triangles.Add(baseIdx + 0);
                data.Triangles.Add(baseIdx + 1);
                data.Triangles.Add(baseIdx + 2);
                data.Triangles.Add(baseIdx + 0);
                data.Triangles.Add(baseIdx + 2);
                data.Triangles.Add(baseIdx + 3);
            }

            return data;
        }

        public static void ComputeSmoothNormals(OpenVfxObjMeshData data)
        {
            data.Normals.Clear();
            int count = data.Vertices.Count;
            var acc = new Vector3[count];

            for (int t = 0; t + 2 < data.Triangles.Count; t += 3)
            {
                int i0 = data.Triangles[t];
                int i1 = data.Triangles[t + 1];
                int i2 = data.Triangles[t + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= count || i1 >= count || i2 >= count) continue;

                // Unity LHS: Cross(p1 - p0, p2 - p0) points outward for CW front-faces
                Vector3 faceN = Vector3.Cross(data.Vertices[i1] - data.Vertices[i0], data.Vertices[i2] - data.Vertices[i0]);
                acc[i0] += faceN;
                acc[i1] += faceN;
                acc[i2] += faceN;
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 n = acc[i];
                data.Normals.Add(n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up);
            }
        }

        private static Mesh SaveUnityMeshAsset(Mesh mesh, string assetPath)
        {
            string normalized = assetPath.Replace('\\', '/');
            EnsureAssetFolderExists(Path.GetDirectoryName(normalized));

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(normalized);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(mesh, normalized);
            return mesh;
        }

        private static void EnsureAssetFolderExists(string assetDir)
        {
            if (string.IsNullOrWhiteSpace(assetDir)) return;
            string normalized = assetDir.Replace('\\', '/').TrimEnd('/');
            string[] parts = normalized.Split('/');
            if (parts.Length == 0) return;

            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static Vector3 ConvertPointToUnityLhs(float x, float y, float z, bool isRhsYUp, bool isRhsZUp)
        {
            if (isRhsYUp) return new Vector3(-x, y, z);
            if (isRhsZUp) return new Vector3(x, z, y);
            return new Vector3(x, y, z);
        }

        private static void AppendFaceVertex(StringBuilder sb, int index1Based, bool hasUvs, bool hasNormals)
        {
            string idx = index1Based.ToString(CultureInfo.InvariantCulture);
            if (hasUvs && hasNormals)
            {
                sb.Append(idx).Append('/').Append(idx).Append('/').Append(idx);
            }
            else if (hasUvs)
            {
                sb.Append(idx).Append('/').Append(idx);
            }
            else if (hasNormals)
            {
                sb.Append(idx).Append("//").Append(idx);
            }
            else
            {
                sb.Append(idx);
            }
        }

        private static bool TryParseFaceToken(
            string token,
            int posCount,
            int uvCount,
            int normCount,
            out ObjVertexTuple tuple)
        {
            tuple = default;
            if (string.IsNullOrEmpty(token)) return false;

            string[] segs = token.Split('/');
            if (segs.Length == 0 || !TryResolveObjIndex(segs[0], posCount, out int vIdx))
            {
                return false;
            }

            int vtIdx = -1;
            if (segs.Length >= 2 && !string.IsNullOrEmpty(segs[1]))
            {
                TryResolveObjIndex(segs[1], uvCount, out vtIdx);
            }

            int vnIdx = -1;
            if (segs.Length >= 3 && !string.IsNullOrEmpty(segs[2]))
            {
                TryResolveObjIndex(segs[2], normCount, out vnIdx);
            }

            tuple = new ObjVertexTuple(vIdx, vtIdx, vnIdx);
            return true;
        }

        private static bool TryResolveObjIndex(string text, int count, out int zeroBased)
        {
            zeroBased = -1;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int raw) || raw == 0)
            {
                return false;
            }

            int idx = raw > 0 ? raw - 1 : count + raw;
            if (idx < 0 || idx >= count)
            {
                return false;
            }

            zeroBased = idx;
            return true;
        }

        private static string[] SplitWhitespace(string line)
        {
            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static float ParseFloat(string text)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        }

        private static byte FloatToByte(float v)
        {
            float clamped = v < 0f ? 0f : (v > 1f ? 1f : v);
            return (byte)Math.Round(clamped * 255f);
        }
    }
}
