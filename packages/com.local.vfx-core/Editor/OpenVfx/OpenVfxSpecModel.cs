using System;
using System.Collections.Generic;
using System.Text;
using Local.VfxCore.Editor.ParamTool;

namespace Local.VfxCore.Editor.OpenVfx
{
    /// <summary>
    /// Schema constants and identifier helpers strictly aligned with docs/schemas/vfx_spec.v1.schema.json.
    /// </summary>
    public static class OpenVfxSchemaConstants
    {
        public const string SchemaVersion = "openvfx.spec/1.0";
        public const string SpecFileName = "vfx_spec.v1.json";

        public const string StyleAnimeCel = "anime_cel";
        public const string StyleInkWash = "ink_wash";
        public const string StyleCyberGlitch = "cyber_glitch";
        public const string StyleStylizedPbr = "stylized_pbr";

        public static readonly string[] AllStyles =
        {
            StyleAnimeCel,
            StyleInkWash,
            StyleCyberGlitch,
            StyleStylizedPbr
        };

        public const string ContractFlowDissolve = "flow_dissolve";
        public const string ContractFresnelShield = "fresnel_shield";
        public const string ContractRibbonTrail = "ribbon_trail";
        public const string ContractHeatHaze = "heat_haze";
        public const string ContractCelMeshExplosion = "cel_mesh_explosion";
        public const string ContractInkSlash = "ink_slash";
        public const string ContractCyberPolar = "cyber_polar";
        public const string ContractGroundDecal = "ground_decal";
        public const string ContractGpuVfxSwarm = "gpu_vfx_swarm";

        public const string CoordRhsYUp = "rhs_y_up";
        public const string CoordLhsYUp = "lhs_y_up";
        public const string CoordRhsZUp = "rhs_z_up";

        public static string SanitizeIdentifier(string raw, string fallback = "item")
        {
            string source = string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();
            var sb = new StringBuilder(source.Length);
            for (int i = 0; i < source.Length && sb.Length < 64; i++)
            {
                char c = source[i];
                bool isAlpha = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                bool isDigit = c >= '0' && c <= '9';
                if (isAlpha || isDigit || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else if (c == ' ' || c == '.' || c == '/' || c == '\\')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != '_')
                    {
                        sb.Append('_');
                    }
                }
            }

            string cleaned = sb.ToString().Trim('_');
            if (string.IsNullOrEmpty(cleaned))
            {
                cleaned = string.IsNullOrWhiteSpace(fallback) ? "item" : fallback;
            }

            char first = cleaned[0];
            bool startsWithLetter = (first >= 'a' && first <= 'z') || (first >= 'A' && first <= 'Z');
            if (!startsWithLetter)
            {
                cleaned = "v_" + cleaned;
            }

            if (cleaned.Length > 64)
            {
                cleaned = cleaned.Substring(0, 64);
            }

            return cleaned;
        }
    }

    /// <summary>
    /// Scalar or [min, max] numeric range matching vfx_spec.v1.schema.json#/$defs/rangeOrScalar.
    /// </summary>
    public sealed class OpenVfxRange
    {
        public float Min { get; set; }
        public float Max { get; set; }
        public bool IsRange { get; set; }

        public OpenVfxRange()
        {
        }

        public OpenVfxRange(float constant)
        {
            Min = constant;
            Max = constant;
            IsRange = false;
        }

        public OpenVfxRange(float min, float max)
        {
            Min = min;
            Max = max;
            IsRange = Math.Abs(max - min) > 1e-6f;
        }

        public static OpenVfxRange Constant(float value) => new OpenVfxRange(value);
        public static OpenVfxRange Between(float min, float max) => new OpenVfxRange(min, max);

        public OpenVfxRange DeepClone()
        {
            return new OpenVfxRange
            {
                Min = Min,
                Max = Max,
                IsRange = IsRange
            };
        }

        public JsonValue ToJson()
        {
            if (!IsRange && Math.Abs(Max - Min) <= 1e-6f)
            {
                return JsonValue.FromFloat(Min);
            }

            var arr = JsonValue.CreateArray();
            arr.Add(JsonValue.FromFloat(Min));
            arr.Add(JsonValue.FromFloat(Max));
            return arr;
        }

        public static OpenVfxRange FromJson(JsonValue val, float fallback = 0f)
        {
            if (val == null || val.Kind == JsonValueKind.Null)
            {
                return Constant(fallback);
            }

            if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count >= 2)
            {
                float a = val[0].AsFloat(fallback);
                float b = val[1].AsFloat(a);
                return new OpenVfxRange { Min = a, Max = b, IsRange = true };
            }

            if (val.Kind == JsonValueKind.Array && val.ArrayItems.Count == 1)
            {
                return Constant(val[0].AsFloat(fallback));
            }

            return Constant(val.AsFloat(fallback));
        }
    }

    public sealed class OpenVfxTiming
    {
        public float Duration { get; set; } = 2.0f;
        public bool Loop { get; set; } = false;
        public float Warmup { get; set; } = 0.0f;
        public float PeakTime { get; set; } = 0.25f;

        public OpenVfxTiming DeepClone()
        {
            return new OpenVfxTiming
            {
                Duration = Duration,
                Loop = Loop,
                Warmup = Warmup,
                PeakTime = PeakTime
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["duration"] = JsonValue.FromFloat(Duration > 0.001f ? Duration : 0.001f);
            obj["loop"] = JsonValue.FromBool(Loop);
            obj["warmup"] = JsonValue.FromFloat(Math.Max(0f, Warmup));
            obj["peakTime"] = JsonValue.FromFloat(Math.Max(0f, PeakTime));
            return obj;
        }

        public static OpenVfxTiming FromJson(JsonValue obj)
        {
            var timing = new OpenVfxTiming();
            if (obj == null || obj.Kind != JsonValueKind.Object) return timing;
            if (obj.TryGetProperty("duration", out var d)) timing.Duration = d.AsFloat(2.0f);
            if (obj.TryGetProperty("loop", out var l)) timing.Loop = l.AsBool(false);
            if (obj.TryGetProperty("warmup", out var w)) timing.Warmup = w.AsFloat(0.0f);
            if (obj.TryGetProperty("peakTime", out var p)) timing.PeakTime = p.AsFloat(0.25f);
            return timing;
        }
    }

    public sealed class OpenVfxMeshAsset
    {
        public string Id { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Format { get; set; } = "obj";
        public string CoordSpace { get; set; } = OpenVfxSchemaConstants.CoordRhsYUp;
        public string UvConvention { get; set; }
        public bool? HasVertexColorFade { get; set; }
        public string Notes { get; set; }

        public OpenVfxMeshAsset DeepClone()
        {
            return new OpenVfxMeshAsset
            {
                Id = Id,
                Path = Path,
                Format = Format,
                CoordSpace = CoordSpace,
                UvConvention = UvConvention,
                HasVertexColorFade = HasVertexColorFade,
                Notes = Notes
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["id"] = JsonValue.FromString(Id ?? string.Empty);
            obj["path"] = JsonValue.FromString(Path ?? string.Empty);
            obj["format"] = JsonValue.FromString(string.IsNullOrEmpty(Format) ? "obj" : Format);
            obj["coordSpace"] = JsonValue.FromString(string.IsNullOrEmpty(CoordSpace) ? OpenVfxSchemaConstants.CoordRhsYUp : CoordSpace);
            if (!string.IsNullOrEmpty(UvConvention)) obj["uvConvention"] = JsonValue.FromString(UvConvention);
            if (HasVertexColorFade.HasValue) obj["hasVertexColorFade"] = JsonValue.FromBool(HasVertexColorFade.Value);
            if (!string.IsNullOrEmpty(Notes)) obj["notes"] = JsonValue.FromString(Notes);
            return obj;
        }

        public static OpenVfxMeshAsset FromJson(JsonValue obj)
        {
            var m = new OpenVfxMeshAsset();
            if (obj == null || obj.Kind != JsonValueKind.Object) return m;
            if (obj.TryGetProperty("id", out var id)) m.Id = id.AsString(string.Empty);
            if (obj.TryGetProperty("path", out var p)) m.Path = p.AsString(string.Empty);
            if (obj.TryGetProperty("format", out var f)) m.Format = f.AsString("obj");
            if (obj.TryGetProperty("coordSpace", out var c)) m.CoordSpace = c.AsString(OpenVfxSchemaConstants.CoordRhsYUp);
            if (obj.TryGetProperty("uvConvention", out var uv)) m.UvConvention = uv.AsString(null);
            if (obj.TryGetProperty("hasVertexColorFade", out var vc) && vc.Kind == JsonValueKind.Bool) m.HasVertexColorFade = vc.BoolValue;
            if (obj.TryGetProperty("notes", out var n)) m.Notes = n.AsString(null);
            return m;
        }
    }

    public sealed class OpenVfxTextureAsset
    {
        public string Id { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Role { get; set; } = "main";
        public string ColorSpace { get; set; } = "sRGB";
        public string Wrap { get; set; } = "repeat";
        public string Filter { get; set; }
        public bool? Mipmaps { get; set; }
        public bool? AlphaIsTransparency { get; set; }
        public int? LutRowCount { get; set; }
        public string Notes { get; set; }

        public OpenVfxTextureAsset DeepClone()
        {
            return new OpenVfxTextureAsset
            {
                Id = Id,
                Path = Path,
                Role = Role,
                ColorSpace = ColorSpace,
                Wrap = Wrap,
                Filter = Filter,
                Mipmaps = Mipmaps,
                AlphaIsTransparency = AlphaIsTransparency,
                LutRowCount = LutRowCount,
                Notes = Notes
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["id"] = JsonValue.FromString(Id ?? string.Empty);
            obj["path"] = JsonValue.FromString(Path ?? string.Empty);
            obj["role"] = JsonValue.FromString(string.IsNullOrEmpty(Role) ? "main" : Role);
            obj["colorSpace"] = JsonValue.FromString(string.IsNullOrEmpty(ColorSpace) ? "sRGB" : ColorSpace);
            obj["wrap"] = JsonValue.FromString(string.IsNullOrEmpty(Wrap) ? "repeat" : Wrap);
            if (!string.IsNullOrEmpty(Filter)) obj["filter"] = JsonValue.FromString(Filter);
            if (Mipmaps.HasValue) obj["mipmaps"] = JsonValue.FromBool(Mipmaps.Value);
            if (AlphaIsTransparency.HasValue) obj["alphaIsTransparency"] = JsonValue.FromBool(AlphaIsTransparency.Value);
            if (LutRowCount.HasValue) obj["lutRowCount"] = JsonValue.FromInt(LutRowCount.Value);
            if (!string.IsNullOrEmpty(Notes)) obj["notes"] = JsonValue.FromString(Notes);
            return obj;
        }

        public static OpenVfxTextureAsset FromJson(JsonValue obj)
        {
            var t = new OpenVfxTextureAsset();
            if (obj == null || obj.Kind != JsonValueKind.Object) return t;
            if (obj.TryGetProperty("id", out var id)) t.Id = id.AsString(string.Empty);
            if (obj.TryGetProperty("path", out var p)) t.Path = p.AsString(string.Empty);
            if (obj.TryGetProperty("role", out var r)) t.Role = r.AsString("main");
            if (obj.TryGetProperty("colorSpace", out var cs)) t.ColorSpace = cs.AsString("sRGB");
            if (obj.TryGetProperty("wrap", out var w)) t.Wrap = w.AsString("repeat");
            if (obj.TryGetProperty("filter", out var f)) t.Filter = f.AsString(null);
            if (obj.TryGetProperty("mipmaps", out var mm) && mm.Kind == JsonValueKind.Bool) t.Mipmaps = mm.BoolValue;
            if (obj.TryGetProperty("alphaIsTransparency", out var ai) && ai.Kind == JsonValueKind.Bool) t.AlphaIsTransparency = ai.BoolValue;
            if (obj.TryGetProperty("lutRowCount", out var lr) && (lr.Kind == JsonValueKind.Integer || lr.Kind == JsonValueKind.Number)) t.LutRowCount = lr.AsInt(4);
            if (obj.TryGetProperty("notes", out var n)) t.Notes = n.AsString(null);
            return t;
        }
    }

    public sealed class OpenVfxAssets
    {
        public List<OpenVfxMeshAsset> Meshes { get; set; } = new List<OpenVfxMeshAsset>();
        public List<OpenVfxTextureAsset> Textures { get; set; } = new List<OpenVfxTextureAsset>();

        public OpenVfxAssets DeepClone()
        {
            var copy = new OpenVfxAssets();
            for (int i = 0; i < Meshes.Count; i++) copy.Meshes.Add(Meshes[i].DeepClone());
            for (int i = 0; i < Textures.Count; i++) copy.Textures.Add(Textures[i].DeepClone());
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            var meshesArr = JsonValue.CreateArray();
            for (int i = 0; i < Meshes.Count; i++) meshesArr.Add(Meshes[i].ToJson());
            obj["meshes"] = meshesArr;

            var texArr = JsonValue.CreateArray();
            for (int i = 0; i < Textures.Count; i++) texArr.Add(Textures[i].ToJson());
            obj["textures"] = texArr;
            return obj;
        }

        public static OpenVfxAssets FromJson(JsonValue obj)
        {
            var assets = new OpenVfxAssets();
            if (obj == null || obj.Kind != JsonValueKind.Object) return assets;
            if (obj.TryGetProperty("meshes", out var mArr) && mArr.Kind == JsonValueKind.Array)
            {
                for (int i = 0; i < mArr.ArrayItems.Count; i++)
                {
                    assets.Meshes.Add(OpenVfxMeshAsset.FromJson(mArr[i]));
                }
            }

            if (obj.TryGetProperty("textures", out var tArr) && tArr.Kind == JsonValueKind.Array)
            {
                for (int i = 0; i < tArr.ArrayItems.Count; i++)
                {
                    assets.Textures.Add(OpenVfxTextureAsset.FromJson(tArr[i]));
                }
            }

            return assets;
        }
    }

    public sealed class OpenVfxMaterialSpec
    {
        public string Id { get; set; } = string.Empty;
        public string ShaderContract { get; set; } = OpenVfxSchemaConstants.ContractFlowDissolve;
        public string BlendMode { get; set; } = "alpha";
        public string CullMode { get; set; } = "off";
        public float[] ColorTint { get; set; }
        public float? EmissionIntensity { get; set; }
        public bool? UseCustomStreams { get; set; }
        public SortedDictionary<string, string> Textures { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public SortedDictionary<string, JsonValue> Params { get; set; } = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal);
        public SortedDictionary<string, JsonValue> StyleOverrides { get; set; } = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal);

        public OpenVfxMaterialSpec DeepClone()
        {
            var copy = new OpenVfxMaterialSpec
            {
                Id = Id,
                ShaderContract = ShaderContract,
                BlendMode = BlendMode,
                CullMode = CullMode,
                ColorTint = ColorTint != null ? (float[])ColorTint.Clone() : null,
                EmissionIntensity = EmissionIntensity,
                UseCustomStreams = UseCustomStreams
            };
            foreach (var kv in Textures) copy.Textures[kv.Key] = kv.Value;
            foreach (var kv in Params) copy.Params[kv.Key] = kv.Value != null ? kv.Value.DeepClone() : JsonValue.Null;
            foreach (var kv in StyleOverrides) copy.StyleOverrides[kv.Key] = kv.Value != null ? kv.Value.DeepClone() : JsonValue.Null;
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["id"] = JsonValue.FromString(Id ?? string.Empty);
            obj["shaderContract"] = JsonValue.FromString(string.IsNullOrEmpty(ShaderContract) ? OpenVfxSchemaConstants.ContractFlowDissolve : ShaderContract);
            obj["blendMode"] = JsonValue.FromString(string.IsNullOrEmpty(BlendMode) ? "alpha" : BlendMode);
            obj["cullMode"] = JsonValue.FromString(string.IsNullOrEmpty(CullMode) ? "off" : CullMode);

            if (ColorTint != null && ColorTint.Length == 4)
            {
                obj["colorTint"] = OpenVfxJsonHelpers.FloatArrayToJson(ColorTint);
            }

            if (EmissionIntensity.HasValue)
            {
                obj["emissionIntensity"] = JsonValue.FromFloat(Math.Max(0f, EmissionIntensity.Value));
            }

            if (UseCustomStreams.HasValue)
            {
                obj["useCustomStreams"] = JsonValue.FromBool(UseCustomStreams.Value);
            }

            if (Textures != null && Textures.Count > 0)
            {
                var texObj = JsonValue.CreateObject();
                foreach (var kv in Textures)
                {
                    texObj[kv.Key] = JsonValue.FromString(kv.Value ?? string.Empty);
                }
                obj["textures"] = texObj;
            }

            if (Params != null && Params.Count > 0)
            {
                var paramsObj = JsonValue.CreateObject();
                foreach (var kv in Params)
                {
                    if (kv.Value != null && kv.Value.Kind != JsonValueKind.Null)
                    {
                        paramsObj[kv.Key] = kv.Value.DeepClone();
                    }
                }
                if (paramsObj.ObjectItems.Count > 0)
                {
                    obj["params"] = paramsObj;
                }
            }

            if (StyleOverrides != null && StyleOverrides.Count > 0)
            {
                var soObj = JsonValue.CreateObject();
                foreach (var kv in StyleOverrides)
                {
                    if (kv.Value != null && kv.Value.Kind == JsonValueKind.Object)
                    {
                        soObj[kv.Key] = kv.Value.DeepClone();
                    }
                }
                if (soObj.ObjectItems.Count > 0)
                {
                    obj["styleOverrides"] = soObj;
                }
            }

            return obj;
        }

        public static OpenVfxMaterialSpec FromJson(JsonValue obj)
        {
            var m = new OpenVfxMaterialSpec();
            if (obj == null || obj.Kind != JsonValueKind.Object) return m;
            if (obj.TryGetProperty("id", out var id)) m.Id = id.AsString(string.Empty);
            if (obj.TryGetProperty("shaderContract", out var sc)) m.ShaderContract = sc.AsString(OpenVfxSchemaConstants.ContractFlowDissolve);
            if (obj.TryGetProperty("blendMode", out var bm)) m.BlendMode = bm.AsString("alpha");
            if (obj.TryGetProperty("cullMode", out var cm)) m.CullMode = cm.AsString("off");
            if (obj.TryGetProperty("colorTint", out var ct)) m.ColorTint = OpenVfxJsonHelpers.JsonToFloatArray(ct, 4);
            if (obj.TryGetProperty("emissionIntensity", out var ei) && (ei.Kind == JsonValueKind.Number || ei.Kind == JsonValueKind.Integer))
                m.EmissionIntensity = ei.AsFloat(1f);
            if (obj.TryGetProperty("useCustomStreams", out var ucs) && ucs.Kind == JsonValueKind.Bool)
                m.UseCustomStreams = ucs.BoolValue;

            if (obj.TryGetProperty("textures", out var texObj) && texObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in texObj.ObjectItems)
                {
                    string texId = kv.Value.AsString(string.Empty);
                    if (!string.IsNullOrEmpty(texId)) m.Textures[kv.Key] = texId;
                }
            }

            if (obj.TryGetProperty("params", out var pObj) && pObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in pObj.ObjectItems)
                {
                    m.Params[kv.Key] = kv.Value.DeepClone();
                }
            }

            if (obj.TryGetProperty("styleOverrides", out var soObj) && soObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in soObj.ObjectItems)
                {
                    if (kv.Value.Kind == JsonValueKind.Object)
                    {
                        m.StyleOverrides[kv.Key] = kv.Value.DeepClone();
                    }
                }
            }

            return m;
        }
    }

    public sealed class OpenVfxTransformSpec
    {
        public float[] Position { get; set; } = new[] { 0f, 0f, 0f };
        public float[] RotationEuler { get; set; } = new[] { 0f, 0f, 0f };
        public float[] Scale { get; set; } = new[] { 1f, 1f, 1f };

        public OpenVfxTransformSpec DeepClone()
        {
            return new OpenVfxTransformSpec
            {
                Position = (float[])Position.Clone(),
                RotationEuler = (float[])RotationEuler.Clone(),
                Scale = (float[])Scale.Clone()
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["position"] = OpenVfxJsonHelpers.FloatArrayToJson(OpenVfxJsonHelpers.EnsureLength(Position, 3, 0f));
            obj["rotationEuler"] = OpenVfxJsonHelpers.FloatArrayToJson(OpenVfxJsonHelpers.EnsureLength(RotationEuler, 3, 0f));
            obj["scale"] = OpenVfxJsonHelpers.FloatArrayToJson(OpenVfxJsonHelpers.EnsureLength(Scale, 3, 1f));
            return obj;
        }

        public static OpenVfxTransformSpec FromJson(JsonValue obj)
        {
            var tr = new OpenVfxTransformSpec();
            if (obj == null || obj.Kind != JsonValueKind.Object) return tr;
            if (obj.TryGetProperty("position", out var p)) tr.Position = OpenVfxJsonHelpers.JsonToFloatArray(p, 3) ?? new[] { 0f, 0f, 0f };
            if (obj.TryGetProperty("rotationEuler", out var r)) tr.RotationEuler = OpenVfxJsonHelpers.JsonToFloatArray(r, 3) ?? new[] { 0f, 0f, 0f };
            if (obj.TryGetProperty("scale", out var s)) tr.Scale = OpenVfxJsonHelpers.JsonToFloatArray(s, 3) ?? new[] { 1f, 1f, 1f };
            return tr;
        }
    }

    public sealed class OpenVfxLayerTimingSpec
    {
        public float Delay { get; set; } = 0f;
        public OpenVfxRange Lifetime { get; set; } = OpenVfxRange.Constant(1.0f);
        public float? Duration { get; set; }

        public OpenVfxLayerTimingSpec DeepClone()
        {
            return new OpenVfxLayerTimingSpec
            {
                Delay = Delay,
                Lifetime = Lifetime != null ? Lifetime.DeepClone() : OpenVfxRange.Constant(1.0f),
                Duration = Duration
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["delay"] = JsonValue.FromFloat(Math.Max(0f, Delay));
            obj["lifetime"] = (Lifetime ?? OpenVfxRange.Constant(1.0f)).ToJson();
            if (Duration.HasValue) obj["duration"] = JsonValue.FromFloat(Math.Max(0f, Duration.Value));
            return obj;
        }

        public static OpenVfxLayerTimingSpec FromJson(JsonValue obj)
        {
            var t = new OpenVfxLayerTimingSpec();
            if (obj == null || obj.Kind != JsonValueKind.Object) return t;
            if (obj.TryGetProperty("delay", out var d)) t.Delay = d.AsFloat(0f);
            if (obj.TryGetProperty("lifetime", out var lt)) t.Lifetime = OpenVfxRange.FromJson(lt, 1.0f);
            if (obj.TryGetProperty("duration", out var dur) && (dur.Kind == JsonValueKind.Number || dur.Kind == JsonValueKind.Integer))
                t.Duration = dur.AsFloat(1.0f);
            return t;
        }
    }

    public sealed class OpenVfxBurstSpec
    {
        public float Time { get; set; }
        public int Count { get; set; } = 1;
        public int? Cycles { get; set; }
        public float? Interval { get; set; }

        public OpenVfxBurstSpec DeepClone()
        {
            return new OpenVfxBurstSpec
            {
                Time = Time,
                Count = Count,
                Cycles = Cycles,
                Interval = Interval
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["time"] = JsonValue.FromFloat(Math.Max(0f, Time));
            obj["count"] = JsonValue.FromInt(Math.Max(1, Count));
            if (Cycles.HasValue) obj["cycles"] = JsonValue.FromInt(Math.Max(1, Cycles.Value));
            if (Interval.HasValue) obj["interval"] = JsonValue.FromFloat(Math.Max(0f, Interval.Value));
            return obj;
        }

        public static OpenVfxBurstSpec FromJson(JsonValue obj)
        {
            var b = new OpenVfxBurstSpec();
            if (obj == null || obj.Kind != JsonValueKind.Object) return b;
            if (obj.TryGetProperty("time", out var t)) b.Time = t.AsFloat(0f);
            if (obj.TryGetProperty("count", out var c)) b.Count = c.AsInt(1);
            if (obj.TryGetProperty("cycles", out var cy) && (cy.Kind == JsonValueKind.Integer || cy.Kind == JsonValueKind.Number))
                b.Cycles = cy.AsInt(1);
            if (obj.TryGetProperty("interval", out var iv) && (iv.Kind == JsonValueKind.Integer || iv.Kind == JsonValueKind.Number))
                b.Interval = iv.AsFloat(0f);
            return b;
        }
    }

    public sealed class OpenVfxEmissionSpec
    {
        public int? BurstCount { get; set; }
        public float? RateOverTime { get; set; }
        public float? RateOverDistance { get; set; }
        public int? MaxParticles { get; set; }
        public List<OpenVfxBurstSpec> Bursts { get; set; }

        public OpenVfxEmissionSpec DeepClone()
        {
            var copy = new OpenVfxEmissionSpec
            {
                BurstCount = BurstCount,
                RateOverTime = RateOverTime,
                RateOverDistance = RateOverDistance,
                MaxParticles = MaxParticles
            };
            if (Bursts != null)
            {
                copy.Bursts = new List<OpenVfxBurstSpec>(Bursts.Count);
                for (int i = 0; i < Bursts.Count; i++) copy.Bursts.Add(Bursts[i].DeepClone());
            }
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            if (BurstCount.HasValue) obj["burstCount"] = JsonValue.FromInt(Math.Max(0, BurstCount.Value));
            if (RateOverTime.HasValue) obj["rateOverTime"] = JsonValue.FromFloat(Math.Max(0f, RateOverTime.Value));
            if (RateOverDistance.HasValue) obj["rateOverDistance"] = JsonValue.FromFloat(Math.Max(0f, RateOverDistance.Value));
            if (MaxParticles.HasValue) obj["maxParticles"] = JsonValue.FromInt(Math.Max(1, MaxParticles.Value));
            if (Bursts != null && Bursts.Count > 0)
            {
                var arr = JsonValue.CreateArray();
                for (int i = 0; i < Bursts.Count; i++) arr.Add(Bursts[i].ToJson());
                obj["bursts"] = arr;
            }
            return obj;
        }

        public static OpenVfxEmissionSpec FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var e = new OpenVfxEmissionSpec();
            if (obj.TryGetProperty("burstCount", out var bc)) e.BurstCount = bc.AsInt(0);
            if (obj.TryGetProperty("rateOverTime", out var rot)) e.RateOverTime = rot.AsFloat(0f);
            if (obj.TryGetProperty("rateOverDistance", out var rod)) e.RateOverDistance = rod.AsFloat(0f);
            if (obj.TryGetProperty("maxParticles", out var mp)) e.MaxParticles = mp.AsInt(100);
            if (obj.TryGetProperty("bursts", out var bArr) && bArr.Kind == JsonValueKind.Array)
            {
                e.Bursts = new List<OpenVfxBurstSpec>();
                for (int i = 0; i < bArr.ArrayItems.Count; i++)
                {
                    e.Bursts.Add(OpenVfxBurstSpec.FromJson(bArr[i]));
                }
            }
            return e;
        }
    }

    public sealed class OpenVfxMotionSpec
    {
        public OpenVfxRange Speed { get; set; }
        public float? Gravity { get; set; }
        public OpenVfxRange AngularVelocity { get; set; }
        public float? Drag { get; set; }
        public OpenVfxRange StartSize { get; set; }
        public OpenVfxRange StartRotation { get; set; }
        public float? NoiseStrength { get; set; }
        public float? NoiseFrequency { get; set; }
        public string Shape { get; set; }
        public float? ShapeRadius { get; set; }
        public float? ShapeAngle { get; set; }
        public string SimulationSpace { get; set; }
        public string Alignment { get; set; }

        public OpenVfxMotionSpec DeepClone()
        {
            return new OpenVfxMotionSpec
            {
                Speed = Speed != null ? Speed.DeepClone() : null,
                Gravity = Gravity,
                AngularVelocity = AngularVelocity != null ? AngularVelocity.DeepClone() : null,
                Drag = Drag,
                StartSize = StartSize != null ? StartSize.DeepClone() : null,
                StartRotation = StartRotation != null ? StartRotation.DeepClone() : null,
                NoiseStrength = NoiseStrength,
                NoiseFrequency = NoiseFrequency,
                Shape = Shape,
                ShapeRadius = ShapeRadius,
                ShapeAngle = ShapeAngle,
                SimulationSpace = SimulationSpace,
                Alignment = Alignment
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            if (Speed != null) obj["speed"] = Speed.ToJson();
            if (Gravity.HasValue) obj["gravity"] = JsonValue.FromFloat(Gravity.Value);
            if (AngularVelocity != null) obj["angularVelocity"] = AngularVelocity.ToJson();
            if (Drag.HasValue) obj["drag"] = JsonValue.FromFloat(Math.Max(0f, Drag.Value));
            if (StartSize != null) obj["startSize"] = StartSize.ToJson();
            if (StartRotation != null) obj["startRotation"] = StartRotation.ToJson();
            if (NoiseStrength.HasValue) obj["noiseStrength"] = JsonValue.FromFloat(Math.Max(0f, NoiseStrength.Value));
            if (NoiseFrequency.HasValue) obj["noiseFrequency"] = JsonValue.FromFloat(Math.Max(0f, NoiseFrequency.Value));
            if (!string.IsNullOrEmpty(Shape)) obj["shape"] = JsonValue.FromString(Shape);
            if (ShapeRadius.HasValue) obj["shapeRadius"] = JsonValue.FromFloat(Math.Max(0f, ShapeRadius.Value));
            if (ShapeAngle.HasValue) obj["shapeAngle"] = JsonValue.FromFloat(Math.Max(0f, Math.Min(180f, ShapeAngle.Value)));
            if (!string.IsNullOrEmpty(SimulationSpace)) obj["simulationSpace"] = JsonValue.FromString(SimulationSpace);
            if (!string.IsNullOrEmpty(Alignment)) obj["alignment"] = JsonValue.FromString(Alignment);
            return obj;
        }

        public static OpenVfxMotionSpec FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var m = new OpenVfxMotionSpec();
            if (obj.TryGetProperty("speed", out var sp)) m.Speed = OpenVfxRange.FromJson(sp, 0f);
            if (obj.TryGetProperty("gravity", out var g)) m.Gravity = g.AsFloat(0f);
            else if (obj.TryGetProperty("gravityModifier", out var gm)) m.Gravity = gm.AsFloat(0f);
            if (obj.TryGetProperty("angularVelocity", out var av)) m.AngularVelocity = OpenVfxRange.FromJson(av, 0f);
            if (obj.TryGetProperty("drag", out var dr)) m.Drag = dr.AsFloat(0f);
            if (obj.TryGetProperty("startSize", out var ss)) m.StartSize = OpenVfxRange.FromJson(ss, 1f);
            if (obj.TryGetProperty("startRotation", out var sr)) m.StartRotation = OpenVfxRange.FromJson(sr, 0f);
            if (obj.TryGetProperty("noiseStrength", out var ns)) m.NoiseStrength = ns.AsFloat(0f);
            if (obj.TryGetProperty("noiseFrequency", out var nf)) m.NoiseFrequency = nf.AsFloat(1f);
            if (obj.TryGetProperty("shape", out var sh)) m.Shape = sh.AsString(null);
            if (obj.TryGetProperty("shapeRadius", out var shr)) m.ShapeRadius = shr.AsFloat(0.5f);
            if (obj.TryGetProperty("shapeAngle", out var sha)) m.ShapeAngle = sha.AsFloat(25f);
            if (obj.TryGetProperty("simulationSpace", out var sim)) m.SimulationSpace = sim.AsString(null);
            if (obj.TryGetProperty("alignment", out var al)) m.Alignment = al.AsString(null);
            return m;
        }
    }

    public sealed class OpenVfxLightSpec
    {
        public float[] Color { get; set; } = new[] { 1f, 0.85f, 0.6f, 1f };
        public float Intensity { get; set; } = 2.0f;
        public float Range { get; set; } = 6.0f;
        public List<float[]> IntensityOverLifetime { get; set; }

        public OpenVfxLightSpec DeepClone()
        {
            var copy = new OpenVfxLightSpec
            {
                Color = (float[])Color.Clone(),
                Intensity = Intensity,
                Range = Range
            };
            if (IntensityOverLifetime != null)
            {
                copy.IntensityOverLifetime = OpenVfxJsonHelpers.CloneCurve(IntensityOverLifetime);
            }
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["color"] = OpenVfxJsonHelpers.FloatArrayToJson(OpenVfxJsonHelpers.EnsureLength(Color, 4, 1f));
            obj["intensity"] = JsonValue.FromFloat(Math.Max(0f, Intensity));
            obj["range"] = JsonValue.FromFloat(Range > 0.01f ? Range : 0.01f);
            if (IntensityOverLifetime != null && IntensityOverLifetime.Count >= 2)
            {
                obj["intensityOverLifetime"] = OpenVfxJsonHelpers.CurveToJson(IntensityOverLifetime);
            }
            return obj;
        }

        public static OpenVfxLightSpec FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var l = new OpenVfxLightSpec();
            if (obj.TryGetProperty("color", out var c)) l.Color = OpenVfxJsonHelpers.JsonToFloatArray(c, 4) ?? new[] { 1f, 1f, 1f, 1f };
            if (obj.TryGetProperty("intensity", out var i)) l.Intensity = i.AsFloat(2.0f);
            if (obj.TryGetProperty("range", out var r)) l.Range = r.AsFloat(6.0f);
            if (obj.TryGetProperty("intensityOverLifetime", out var curve)) l.IntensityOverLifetime = OpenVfxJsonHelpers.JsonToCurve(curve);
            return l;
        }
    }

    public sealed class OpenVfxDecalSpec
    {
        public float[] Size { get; set; } = new[] { 2.5f, 1.5f, 2.5f };
        public float? FadeDuration { get; set; }
        public string ProjectionMode { get; set; } = "depth_volume";

        public OpenVfxDecalSpec DeepClone()
        {
            return new OpenVfxDecalSpec
            {
                Size = (float[])Size.Clone(),
                FadeDuration = FadeDuration,
                ProjectionMode = ProjectionMode
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["size"] = OpenVfxJsonHelpers.FloatArrayToJson(OpenVfxJsonHelpers.EnsureLength(Size, 3, 1f));
            if (FadeDuration.HasValue) obj["fadeDuration"] = JsonValue.FromFloat(Math.Max(0f, FadeDuration.Value));
            if (!string.IsNullOrEmpty(ProjectionMode)) obj["projectionMode"] = JsonValue.FromString(ProjectionMode);
            return obj;
        }

        public static OpenVfxDecalSpec FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var d = new OpenVfxDecalSpec();
            if (obj.TryGetProperty("size", out var s)) d.Size = OpenVfxJsonHelpers.JsonToFloatArray(s, 3) ?? new[] { 2.5f, 1.5f, 2.5f };
            if (obj.TryGetProperty("fadeDuration", out var fd)) d.FadeDuration = fd.AsFloat(3.0f);
            if (obj.TryGetProperty("projectionMode", out var pm)) d.ProjectionMode = pm.AsString("depth_volume");
            return d;
        }
    }

    public sealed class OpenVfxLayerSpec
    {
        public string Id { get; set; } = string.Empty;
        public string Role { get; set; } = "mesh_emitter";
        public bool? Enabled { get; set; }
        public string MeshId { get; set; }
        public string MaterialId { get; set; }
        public OpenVfxTransformSpec Transform { get; set; } = new OpenVfxTransformSpec();
        public OpenVfxLayerTimingSpec Timing { get; set; } = new OpenVfxLayerTimingSpec();
        public OpenVfxEmissionSpec Emission { get; set; }
        public OpenVfxMotionSpec Motion { get; set; }
        public SortedDictionary<string, List<float[]>> Curves { get; set; } = new SortedDictionary<string, List<float[]>>(StringComparer.Ordinal);
        public OpenVfxLightSpec Light { get; set; }
        public OpenVfxDecalSpec Decal { get; set; }
        public JsonValue Canvas2d { get; set; }

        public OpenVfxLayerSpec DeepClone()
        {
            var copy = new OpenVfxLayerSpec
            {
                Id = Id,
                Role = Role,
                Enabled = Enabled,
                MeshId = MeshId,
                MaterialId = MaterialId,
                Transform = Transform != null ? Transform.DeepClone() : new OpenVfxTransformSpec(),
                Timing = Timing != null ? Timing.DeepClone() : new OpenVfxLayerTimingSpec(),
                Emission = Emission != null ? Emission.DeepClone() : null,
                Motion = Motion != null ? Motion.DeepClone() : null,
                Light = Light != null ? Light.DeepClone() : null,
                Decal = Decal != null ? Decal.DeepClone() : null,
                Canvas2d = Canvas2d != null ? Canvas2d.DeepClone() : null
            };
            foreach (var kv in Curves)
            {
                copy.Curves[kv.Key] = OpenVfxJsonHelpers.CloneCurve(kv.Value);
            }
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["id"] = JsonValue.FromString(Id ?? string.Empty);
            obj["role"] = JsonValue.FromString(string.IsNullOrEmpty(Role) ? "mesh_emitter" : Role);
            if (Enabled.HasValue) obj["enabled"] = JsonValue.FromBool(Enabled.Value);
            if (!string.IsNullOrEmpty(MeshId)) obj["meshId"] = JsonValue.FromString(MeshId);
            if (!string.IsNullOrEmpty(MaterialId)) obj["materialId"] = JsonValue.FromString(MaterialId);
            obj["transform"] = (Transform ?? new OpenVfxTransformSpec()).ToJson();
            obj["timing"] = (Timing ?? new OpenVfxLayerTimingSpec()).ToJson();

            if (Emission != null)
            {
                JsonValue em = Emission.ToJson();
                if (em.ObjectItems.Count > 0) obj["emission"] = em;
            }

            if (Motion != null)
            {
                JsonValue mo = Motion.ToJson();
                if (mo.ObjectItems.Count > 0) obj["motion"] = mo;
            }

            if (Curves != null && Curves.Count > 0)
            {
                var cObj = JsonValue.CreateObject();
                foreach (var kv in Curves)
                {
                    if (kv.Value != null && kv.Value.Count >= 2)
                    {
                        cObj[kv.Key] = OpenVfxJsonHelpers.CurveToJson(kv.Value);
                    }
                }
                if (cObj.ObjectItems.Count > 0) obj["curves"] = cObj;
            }

            if (Light != null) obj["light"] = Light.ToJson();
            if (Decal != null) obj["decal"] = Decal.ToJson();
            if (Canvas2d != null && Canvas2d.Kind == JsonValueKind.Object) obj["canvas2d"] = Canvas2d.DeepClone();
            return obj;
        }

        public static OpenVfxLayerSpec FromJson(JsonValue obj)
        {
            var layer = new OpenVfxLayerSpec();
            if (obj == null || obj.Kind != JsonValueKind.Object) return layer;
            if (obj.TryGetProperty("id", out var id)) layer.Id = id.AsString(string.Empty);
            if (obj.TryGetProperty("role", out var r)) layer.Role = r.AsString("mesh_emitter");
            if (obj.TryGetProperty("enabled", out var en) && en.Kind == JsonValueKind.Bool) layer.Enabled = en.BoolValue;
            if (obj.TryGetProperty("meshId", out var mid)) layer.MeshId = mid.AsString(null);
            if (obj.TryGetProperty("materialId", out var matId)) layer.MaterialId = matId.AsString(null);
            if (obj.TryGetProperty("transform", out var tr)) layer.Transform = OpenVfxTransformSpec.FromJson(tr);
            if (obj.TryGetProperty("timing", out var tm)) layer.Timing = OpenVfxLayerTimingSpec.FromJson(tm);
            if (obj.TryGetProperty("emission", out var em)) layer.Emission = OpenVfxEmissionSpec.FromJson(em);
            if (obj.TryGetProperty("motion", out var mo)) layer.Motion = OpenVfxMotionSpec.FromJson(mo);

            if (obj.TryGetProperty("curves", out var cObj) && cObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in cObj.ObjectItems)
                {
                    var curve = OpenVfxJsonHelpers.JsonToCurve(kv.Value);
                    if (curve != null && curve.Count >= 2)
                    {
                        layer.Curves[kv.Key] = curve;
                    }
                }
            }

            if (obj.TryGetProperty("light", out var lt)) layer.Light = OpenVfxLightSpec.FromJson(lt);
            if (obj.TryGetProperty("decal", out var dc)) layer.Decal = OpenVfxDecalSpec.FromJson(dc);
            if (obj.TryGetProperty("canvas2d", out var c2d) && c2d.Kind == JsonValueKind.Object) layer.Canvas2d = c2d.DeepClone();
            return layer;
        }
    }

    public sealed class OpenVfxImpactFrameHint
    {
        public bool Enabled { get; set; }
        public string Style { get; set; } = "None";
        public float TriggerDelay { get; set; }
        public float FlashDuration { get; set; } = 0.07f;
        public float FlashIntensity { get; set; } = 0.72f;
        public float ShakeAmplitude { get; set; } = 0.08f;
        public float ShakeDuration { get; set; } = 0.14f;

        public OpenVfxImpactFrameHint DeepClone()
        {
            return new OpenVfxImpactFrameHint
            {
                Enabled = Enabled,
                Style = Style,
                TriggerDelay = TriggerDelay,
                FlashDuration = FlashDuration,
                FlashIntensity = FlashIntensity,
                ShakeAmplitude = ShakeAmplitude,
                ShakeDuration = ShakeDuration
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["enabled"] = JsonValue.FromBool(Enabled);
            obj["style"] = JsonValue.FromString(string.IsNullOrEmpty(Style) ? "None" : Style);
            obj["triggerDelay"] = JsonValue.FromFloat(Math.Max(0f, TriggerDelay));
            obj["flashDuration"] = JsonValue.FromFloat(Math.Max(0f, FlashDuration));
            obj["flashIntensity"] = JsonValue.FromFloat(Math.Max(0f, FlashIntensity));
            obj["shakeAmplitude"] = JsonValue.FromFloat(Math.Max(0f, ShakeAmplitude));
            obj["shakeDuration"] = JsonValue.FromFloat(Math.Max(0f, ShakeDuration));
            return obj;
        }

        public static OpenVfxImpactFrameHint FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var h = new OpenVfxImpactFrameHint();
            if (obj.TryGetProperty("enabled", out var en)) h.Enabled = en.AsBool(false);
            if (obj.TryGetProperty("style", out var st)) h.Style = st.AsString("None");
            if (obj.TryGetProperty("triggerDelay", out var td)) h.TriggerDelay = td.AsFloat(0f);
            if (obj.TryGetProperty("flashDuration", out var fd)) h.FlashDuration = fd.AsFloat(0.07f);
            if (obj.TryGetProperty("flashIntensity", out var fi)) h.FlashIntensity = fi.AsFloat(0.72f);
            else if (obj.TryGetProperty("intensity", out var inten)) h.FlashIntensity = inten.AsFloat(0.72f);
            if (obj.TryGetProperty("shakeAmplitude", out var sa)) h.ShakeAmplitude = sa.AsFloat(0.08f);
            if (obj.TryGetProperty("shakeDuration", out var sd)) h.ShakeDuration = sd.AsFloat(0.14f);
            return h;
        }
    }

    public sealed class OpenVfxLayerRenderOverrideHint
    {
        public string RenderMode { get; set; }
        public string RenderAlignment { get; set; }
        public float? StretchedLengthScale { get; set; }
        public float? StretchedVelocityScale { get; set; }
        public float? StartDelay { get; set; }
        public float? GravityModifier { get; set; }
        public float? SortingFudge { get; set; }
        public float[] Pivot { get; set; }
        public float[] DecalScale { get; set; }
        public float[] StartRotation3D { get; set; }
        public float[] AngularVelocity3D { get; set; }
        public string RotationAxes { get; set; }
        public bool? SeparateRotationAxes { get; set; }
        public float[] ShapeRotation { get; set; }

        public OpenVfxLayerRenderOverrideHint DeepClone()
        {
            return new OpenVfxLayerRenderOverrideHint
            {
                RenderMode = RenderMode,
                RenderAlignment = RenderAlignment,
                StretchedLengthScale = StretchedLengthScale,
                StretchedVelocityScale = StretchedVelocityScale,
                StartDelay = StartDelay,
                GravityModifier = GravityModifier,
                SortingFudge = SortingFudge,
                Pivot = Pivot != null ? (float[])Pivot.Clone() : null,
                DecalScale = DecalScale != null ? (float[])DecalScale.Clone() : null,
                StartRotation3D = StartRotation3D != null ? (float[])StartRotation3D.Clone() : null,
                AngularVelocity3D = AngularVelocity3D != null ? (float[])AngularVelocity3D.Clone() : null,
                RotationAxes = RotationAxes,
                SeparateRotationAxes = SeparateRotationAxes,
                ShapeRotation = ShapeRotation != null ? (float[])ShapeRotation.Clone() : null
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            if (!string.IsNullOrEmpty(RenderMode)) obj["renderMode"] = JsonValue.FromString(RenderMode);
            if (!string.IsNullOrEmpty(RenderAlignment)) obj["renderAlignment"] = JsonValue.FromString(RenderAlignment);
            if (StretchedLengthScale.HasValue) obj["stretchedLengthScale"] = JsonValue.FromFloat(StretchedLengthScale.Value);
            if (StretchedVelocityScale.HasValue) obj["stretchedVelocityScale"] = JsonValue.FromFloat(StretchedVelocityScale.Value);
            if (StartDelay.HasValue) obj["startDelay"] = JsonValue.FromFloat(StartDelay.Value);
            if (GravityModifier.HasValue) obj["gravityModifier"] = JsonValue.FromFloat(GravityModifier.Value);
            if (SortingFudge.HasValue) obj["sortingFudge"] = JsonValue.FromFloat(SortingFudge.Value);
            if (Pivot != null && Pivot.Length == 3) obj["pivot"] = OpenVfxJsonHelpers.FloatArrayToJson(Pivot);
            if (DecalScale != null && DecalScale.Length == 3) obj["decalScale"] = OpenVfxJsonHelpers.FloatArrayToJson(DecalScale);
            if (StartRotation3D != null && StartRotation3D.Length == 3) obj["startRotation3D"] = OpenVfxJsonHelpers.FloatArrayToJson(StartRotation3D);
            if (AngularVelocity3D != null && AngularVelocity3D.Length == 3) obj["angularVelocity3D"] = OpenVfxJsonHelpers.FloatArrayToJson(AngularVelocity3D);
            if (!string.IsNullOrEmpty(RotationAxes)) obj["rotationAxes"] = JsonValue.FromString(RotationAxes);
            if (SeparateRotationAxes.HasValue) obj["separateRotationAxes"] = JsonValue.FromBool(SeparateRotationAxes.Value);
            if (ShapeRotation != null && ShapeRotation.Length == 3) obj["shapeRotation"] = OpenVfxJsonHelpers.FloatArrayToJson(ShapeRotation);
            return obj;
        }

        public static OpenVfxLayerRenderOverrideHint FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object) return null;
            var o = new OpenVfxLayerRenderOverrideHint();
            if (obj.TryGetProperty("renderMode", out var rm)) o.RenderMode = rm.AsString(null);
            if (obj.TryGetProperty("renderAlignment", out var ra)) o.RenderAlignment = ra.AsString(null);
            else if (obj.TryGetProperty("alignment", out var al)) o.RenderAlignment = al.AsString(null);
            if (obj.TryGetProperty("stretchedLengthScale", out var sls)) o.StretchedLengthScale = sls.AsFloat(2.0f);
            else if (obj.TryGetProperty("lengthScale", out var ls)) o.StretchedLengthScale = ls.AsFloat(2.0f);
            if (obj.TryGetProperty("stretchedVelocityScale", out var svs)) o.StretchedVelocityScale = svs.AsFloat(0.1f);
            else if (obj.TryGetProperty("velocityScale", out var vs)) o.StretchedVelocityScale = vs.AsFloat(0.1f);
            if (obj.TryGetProperty("startDelay", out var sd)) o.StartDelay = sd.AsFloat(0f);
            if (obj.TryGetProperty("gravityModifier", out var gm)) o.GravityModifier = gm.AsFloat(0f);
            if (obj.TryGetProperty("sortingFudge", out var sf)) o.SortingFudge = sf.AsFloat(0f);
            if (obj.TryGetProperty("pivot", out var pv)) o.Pivot = OpenVfxJsonHelpers.JsonToFloatArray(pv, 3);
            if (obj.TryGetProperty("decalScale", out var ds)) o.DecalScale = OpenVfxJsonHelpers.JsonToFloatArray(ds, 3);
            if (obj.TryGetProperty("startRotation3D", out var sr3)) o.StartRotation3D = OpenVfxJsonHelpers.JsonToFloatArray(sr3, 3);
            if (obj.TryGetProperty("angularVelocity3D", out var av3)) o.AngularVelocity3D = OpenVfxJsonHelpers.JsonToFloatArray(av3, 3);
            if (obj.TryGetProperty("rotationAxes", out var rax)) o.RotationAxes = rax.AsString(null);
            if (obj.TryGetProperty("separateRotationAxes", out var sra) && sra.Kind == JsonValueKind.Bool) o.SeparateRotationAxes = sra.BoolValue;
            if (obj.TryGetProperty("shapeRotation", out var shr)) o.ShapeRotation = OpenVfxJsonHelpers.JsonToFloatArray(shr, 3);
            return o;
        }
    }

    public sealed class OpenVfxUnityHints
    {
        public string RenderPipeline { get; set; } = "URP17";
        public SortedDictionary<string, string> ShaderMapOverride { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public bool? UseVfxGraph { get; set; }
        public OpenVfxImpactFrameHint ImpactFrame { get; set; }
        public SortedDictionary<string, OpenVfxLayerRenderOverrideHint> LayerRenderOverrides { get; set; } =
            new SortedDictionary<string, OpenVfxLayerRenderOverrideHint>(StringComparer.Ordinal);

        public OpenVfxUnityHints DeepClone()
        {
            var copy = new OpenVfxUnityHints
            {
                RenderPipeline = RenderPipeline,
                UseVfxGraph = UseVfxGraph,
                ImpactFrame = ImpactFrame != null ? ImpactFrame.DeepClone() : null
            };
            foreach (var kv in ShaderMapOverride) copy.ShaderMapOverride[kv.Key] = kv.Value;
            foreach (var kv in LayerRenderOverrides)
            {
                if (kv.Value != null) copy.LayerRenderOverrides[kv.Key] = kv.Value.DeepClone();
            }
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["renderPipeline"] = JsonValue.FromString(string.IsNullOrEmpty(RenderPipeline) ? "URP17" : RenderPipeline);
            var mapObj = JsonValue.CreateObject();
            foreach (var kv in ShaderMapOverride) mapObj[kv.Key] = JsonValue.FromString(kv.Value ?? string.Empty);
            obj["shaderMapOverride"] = mapObj;
            if (UseVfxGraph.HasValue) obj["useVfxGraph"] = JsonValue.FromBool(UseVfxGraph.Value);
            if (ImpactFrame != null) obj["impactFrame"] = ImpactFrame.ToJson();
            if (LayerRenderOverrides != null && LayerRenderOverrides.Count > 0)
            {
                var ovObj = JsonValue.CreateObject();
                foreach (var kv in LayerRenderOverrides)
                {
                    if (kv.Value != null) ovObj[kv.Key] = kv.Value.ToJson();
                }
                if (ovObj.ObjectItems.Count > 0) obj["layerRenderOverrides"] = ovObj;
            }
            return obj;
        }

        public static OpenVfxUnityHints FromJson(JsonValue obj)
        {
            var h = new OpenVfxUnityHints();
            if (obj == null || obj.Kind != JsonValueKind.Object) return h;
            if (obj.TryGetProperty("renderPipeline", out var rp)) h.RenderPipeline = rp.AsString("URP17");
            if (obj.TryGetProperty("useVfxGraph", out var vfx) && vfx.Kind == JsonValueKind.Bool) h.UseVfxGraph = vfx.BoolValue;
            if (obj.TryGetProperty("shaderMapOverride", out var sm) && sm.Kind == JsonValueKind.Object)
            {
                foreach (var kv in sm.ObjectItems)
                {
                    string v = kv.Value.AsString(string.Empty);
                    if (!string.IsNullOrEmpty(v)) h.ShaderMapOverride[kv.Key] = v;
                }
            }
            if (obj.TryGetProperty("impactFrame", out var imp) && imp.Kind == JsonValueKind.Object)
            {
                h.ImpactFrame = OpenVfxImpactFrameHint.FromJson(imp);
            }
            if (obj.TryGetProperty("layerRenderOverrides", out var lro) && lro.Kind == JsonValueKind.Object)
            {
                foreach (var kv in lro.ObjectItems)
                {
                    var item = OpenVfxLayerRenderOverrideHint.FromJson(kv.Value);
                    if (item != null) h.LayerRenderOverrides[kv.Key] = item;
                }
            }
            return h;
        }
    }

    public sealed class OpenVfxUnrealHints
    {
        public string NiagaraTemplate { get; set; } = "NS_OpenVFX_MeshBurst";
        public string MaterialDomain { get; set; } = "Surface";
        public string ShadingModel { get; set; } = "Unlit";
        public SortedDictionary<string, string> ShaderContractMap { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public OpenVfxUnrealHints DeepClone()
        {
            var copy = new OpenVfxUnrealHints
            {
                NiagaraTemplate = NiagaraTemplate,
                MaterialDomain = MaterialDomain,
                ShadingModel = ShadingModel
            };
            foreach (var kv in ShaderContractMap) copy.ShaderContractMap[kv.Key] = kv.Value;
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["niagaraTemplate"] = JsonValue.FromString(NiagaraTemplate ?? "NS_OpenVFX_MeshBurst");
            obj["materialDomain"] = JsonValue.FromString(MaterialDomain ?? "Surface");
            if (!string.IsNullOrEmpty(ShadingModel)) obj["shadingModel"] = JsonValue.FromString(ShadingModel);
            if (ShaderContractMap.Count > 0)
            {
                var map = JsonValue.CreateObject();
                foreach (var kv in ShaderContractMap) map[kv.Key] = JsonValue.FromString(kv.Value);
                obj["shaderContractMap"] = map;
            }
            return obj;
        }

        public static OpenVfxUnrealHints FromJson(JsonValue obj)
        {
            var h = new OpenVfxUnrealHints();
            if (obj == null || obj.Kind != JsonValueKind.Object) return h;
            if (obj.TryGetProperty("niagaraTemplate", out var nt)) h.NiagaraTemplate = nt.AsString("NS_OpenVFX_MeshBurst");
            if (obj.TryGetProperty("materialDomain", out var md)) h.MaterialDomain = md.AsString("Surface");
            if (obj.TryGetProperty("shadingModel", out var sm)) h.ShadingModel = sm.AsString("Unlit");
            if (obj.TryGetProperty("shaderContractMap", out var map) && map.Kind == JsonValueKind.Object)
            {
                foreach (var kv in map.ObjectItems)
                {
                    string v = kv.Value.AsString(string.Empty);
                    if (!string.IsNullOrEmpty(v)) h.ShaderContractMap[kv.Key] = v;
                }
            }
            return h;
        }
    }

    public sealed class OpenVfxGodotHints
    {
        public string NodeType { get; set; } = "GPUParticles3D";
        public string ShaderType { get; set; } = "spatial";
        public string CanvasItemMode { get; set; }
        public SortedDictionary<string, string> ShaderContractMap { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public OpenVfxGodotHints DeepClone()
        {
            var copy = new OpenVfxGodotHints
            {
                NodeType = NodeType,
                ShaderType = ShaderType,
                CanvasItemMode = CanvasItemMode
            };
            foreach (var kv in ShaderContractMap) copy.ShaderContractMap[kv.Key] = kv.Value;
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["nodeType"] = JsonValue.FromString(NodeType ?? "GPUParticles3D");
            obj["shaderType"] = JsonValue.FromString(ShaderType ?? "spatial");
            if (!string.IsNullOrEmpty(CanvasItemMode)) obj["canvasItemMode"] = JsonValue.FromString(CanvasItemMode);
            if (ShaderContractMap.Count > 0)
            {
                var map = JsonValue.CreateObject();
                foreach (var kv in ShaderContractMap) map[kv.Key] = JsonValue.FromString(kv.Value);
                obj["shaderContractMap"] = map;
            }
            return obj;
        }

        public static OpenVfxGodotHints FromJson(JsonValue obj)
        {
            var h = new OpenVfxGodotHints();
            if (obj == null || obj.Kind != JsonValueKind.Object) return h;
            if (obj.TryGetProperty("nodeType", out var nt)) h.NodeType = nt.AsString("GPUParticles3D");
            if (obj.TryGetProperty("shaderType", out var st)) h.ShaderType = st.AsString("spatial");
            if (obj.TryGetProperty("canvasItemMode", out var ci)) h.CanvasItemMode = ci.AsString(null);
            if (obj.TryGetProperty("shaderContractMap", out var map) && map.Kind == JsonValueKind.Object)
            {
                foreach (var kv in map.ObjectItems)
                {
                    string v = kv.Value.AsString(string.Empty);
                    if (!string.IsNullOrEmpty(v)) h.ShaderContractMap[kv.Key] = v;
                }
            }
            return h;
        }
    }

    public sealed class OpenVfxEngineHints
    {
        public OpenVfxUnityHints Unity { get; set; } = new OpenVfxUnityHints();
        public OpenVfxUnrealHints Unreal { get; set; } = new OpenVfxUnrealHints();
        public OpenVfxGodotHints Godot { get; set; } = new OpenVfxGodotHints();

        public OpenVfxEngineHints DeepClone()
        {
            return new OpenVfxEngineHints
            {
                Unity = Unity != null ? Unity.DeepClone() : new OpenVfxUnityHints(),
                Unreal = Unreal != null ? Unreal.DeepClone() : new OpenVfxUnrealHints(),
                Godot = Godot != null ? Godot.DeepClone() : new OpenVfxGodotHints()
            };
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["unity"] = (Unity ?? new OpenVfxUnityHints()).ToJson();
            obj["unreal"] = (Unreal ?? new OpenVfxUnrealHints()).ToJson();
            obj["godot"] = (Godot ?? new OpenVfxGodotHints()).ToJson();
            return obj;
        }

        public static OpenVfxEngineHints FromJson(JsonValue obj)
        {
            var hints = new OpenVfxEngineHints();
            if (obj == null || obj.Kind != JsonValueKind.Object) return hints;
            if (obj.TryGetProperty("unity", out var u)) hints.Unity = OpenVfxUnityHints.FromJson(u);
            if (obj.TryGetProperty("unreal", out var ue)) hints.Unreal = OpenVfxUnrealHints.FromJson(ue);
            if (obj.TryGetProperty("godot", out var gd)) hints.Godot = OpenVfxGodotHints.FromJson(gd);
            return hints;
        }
    }

    /// <summary>
    /// Root strongly-typed model for a cross-engine vfx_spec.v1.json document.
    /// Deterministic JSON round-trip powered by Local.VfxCore.Editor.ParamTool.DeterministicJson.
    /// </summary>
    public sealed class OpenVfxSpec
    {
        public string SchemaVersion { get; set; } = OpenVfxSchemaConstants.SchemaVersion;
        public string Id { get; set; } = "fx_unnamed";
        public string DisplayName { get; set; } = "Unnamed VFX";
        public string Dimension { get; set; } = "3D";
        public string Category { get; set; } = "burst";
        public string StyleProfile { get; set; } = OpenVfxSchemaConstants.StyleStylizedPbr;
        public List<string> SupportedStyles { get; set; } = new List<string>(OpenVfxSchemaConstants.AllStyles);
        public OpenVfxTiming Timing { get; set; } = new OpenVfxTiming();
        public OpenVfxAssets Assets { get; set; } = new OpenVfxAssets();
        public List<OpenVfxMaterialSpec> Materials { get; set; } = new List<OpenVfxMaterialSpec>();
        public List<OpenVfxLayerSpec> Layers { get; set; } = new List<OpenVfxLayerSpec>();
        public OpenVfxEngineHints EngineHints { get; set; } = new OpenVfxEngineHints();
        public JsonValue Pipeline { get; set; }
        public JsonValue Metadata { get; set; }

        public OpenVfxSpec DeepClone()
        {
            var copy = new OpenVfxSpec
            {
                SchemaVersion = SchemaVersion,
                Id = Id,
                DisplayName = DisplayName,
                Dimension = Dimension,
                Category = Category,
                StyleProfile = StyleProfile,
                SupportedStyles = new List<string>(SupportedStyles),
                Timing = Timing != null ? Timing.DeepClone() : new OpenVfxTiming(),
                Assets = Assets != null ? Assets.DeepClone() : new OpenVfxAssets(),
                EngineHints = EngineHints != null ? EngineHints.DeepClone() : new OpenVfxEngineHints(),
                Pipeline = Pipeline != null ? Pipeline.DeepClone() : null,
                Metadata = Metadata != null ? Metadata.DeepClone() : null
            };
            for (int i = 0; i < Materials.Count; i++) copy.Materials.Add(Materials[i].DeepClone());
            for (int i = 0; i < Layers.Count; i++) copy.Layers.Add(Layers[i].DeepClone());
            return copy;
        }

        public JsonValue ToJson()
        {
            var obj = JsonValue.CreateObject();
            obj["schemaVersion"] = JsonValue.FromString(string.IsNullOrEmpty(SchemaVersion) ? OpenVfxSchemaConstants.SchemaVersion : SchemaVersion);
            obj["id"] = JsonValue.FromString(OpenVfxSchemaConstants.SanitizeIdentifier(Id, "fx_unnamed"));
            obj["displayName"] = JsonValue.FromString(string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName);
            obj["dimension"] = JsonValue.FromString(string.IsNullOrEmpty(Dimension) ? "3D" : Dimension);
            obj["category"] = JsonValue.FromString(string.IsNullOrEmpty(Category) ? "custom" : Category);
            obj["styleProfile"] = JsonValue.FromString(OpenVfxStylePresets.IsSupportedStyle(StyleProfile) ? StyleProfile : OpenVfxSchemaConstants.StyleStylizedPbr);

            var stylesArr = JsonValue.CreateArray();
            var seenStyles = new HashSet<string>(StringComparer.Ordinal);
            if (SupportedStyles != null)
            {
                for (int i = 0; i < SupportedStyles.Count; i++)
                {
                    string st = SupportedStyles[i];
                    if (OpenVfxStylePresets.IsSupportedStyle(st) && seenStyles.Add(st))
                    {
                        stylesArr.Add(JsonValue.FromString(st));
                    }
                }
            }
            if (stylesArr.ArrayItems.Count == 0)
            {
                for (int i = 0; i < OpenVfxSchemaConstants.AllStyles.Length; i++)
                {
                    stylesArr.Add(JsonValue.FromString(OpenVfxSchemaConstants.AllStyles[i]));
                }
            }
            obj["supportedStyles"] = stylesArr;

            obj["timing"] = (Timing ?? new OpenVfxTiming()).ToJson();
            obj["assets"] = (Assets ?? new OpenVfxAssets()).ToJson();

            var matsArr = JsonValue.CreateArray();
            for (int i = 0; i < Materials.Count; i++) matsArr.Add(Materials[i].ToJson());
            obj["materials"] = matsArr;

            var layersArr = JsonValue.CreateArray();
            for (int i = 0; i < Layers.Count; i++) layersArr.Add(Layers[i].ToJson());
            obj["layers"] = layersArr;

            if (EngineHints != null) obj["engineHints"] = EngineHints.ToJson();
            if (Pipeline != null && Pipeline.Kind == JsonValueKind.Object) obj["pipeline"] = Pipeline.DeepClone();
            if (Metadata != null && Metadata.Kind == JsonValueKind.Object) obj["metadata"] = Metadata.DeepClone();
            return obj;
        }

        public string ToJsonString(bool indented = true)
        {
            return DeterministicJson.Serialize(ToJson(), indented);
        }

        public static OpenVfxSpec FromJsonString(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("OpenVFX spec JSON cannot be empty.", nameof(json));
            }
            return FromJson(DeterministicJson.Parse(json));
        }

        public static OpenVfxSpec FromJson(JsonValue obj)
        {
            if (obj == null || obj.Kind != JsonValueKind.Object)
            {
                throw new FormatException("OpenVFX spec root must be a JSON object.");
            }

            var spec = new OpenVfxSpec();
            if (obj.TryGetProperty("schemaVersion", out var sv)) spec.SchemaVersion = sv.AsString(OpenVfxSchemaConstants.SchemaVersion);
            if (obj.TryGetProperty("id", out var id)) spec.Id = id.AsString("fx_unnamed");
            if (obj.TryGetProperty("displayName", out var dn)) spec.DisplayName = dn.AsString(spec.Id);
            if (obj.TryGetProperty("dimension", out var dim)) spec.Dimension = dim.AsString("3D");
            if (obj.TryGetProperty("category", out var cat)) spec.Category = cat.AsString("custom");
            if (obj.TryGetProperty("styleProfile", out var sp)) spec.StyleProfile = sp.AsString(OpenVfxSchemaConstants.StyleStylizedPbr);

            if (obj.TryGetProperty("supportedStyles", out var ss) && ss.Kind == JsonValueKind.Array)
            {
                spec.SupportedStyles = new List<string>();
                for (int i = 0; i < ss.ArrayItems.Count; i++)
                {
                    string st = ss[i].AsString(null);
                    if (!string.IsNullOrEmpty(st)) spec.SupportedStyles.Add(st);
                }
            }

            if (obj.TryGetProperty("timing", out var tm)) spec.Timing = OpenVfxTiming.FromJson(tm);
            if (obj.TryGetProperty("assets", out var assets)) spec.Assets = OpenVfxAssets.FromJson(assets);

            if (obj.TryGetProperty("materials", out var mats) && mats.Kind == JsonValueKind.Array)
            {
                spec.Materials = new List<OpenVfxMaterialSpec>();
                for (int i = 0; i < mats.ArrayItems.Count; i++)
                {
                    spec.Materials.Add(OpenVfxMaterialSpec.FromJson(mats[i]));
                }
            }

            if (obj.TryGetProperty("layers", out var layers) && layers.Kind == JsonValueKind.Array)
            {
                spec.Layers = new List<OpenVfxLayerSpec>();
                for (int i = 0; i < layers.ArrayItems.Count; i++)
                {
                    spec.Layers.Add(OpenVfxLayerSpec.FromJson(layers[i]));
                }
            }

            if (obj.TryGetProperty("engineHints", out var eh)) spec.EngineHints = OpenVfxEngineHints.FromJson(eh);
            if (obj.TryGetProperty("pipeline", out var pl) && pl.Kind == JsonValueKind.Object) spec.Pipeline = pl.DeepClone();
            if (obj.TryGetProperty("metadata", out var md) && md.Kind == JsonValueKind.Object) spec.Metadata = md.DeepClone();
            return spec;
        }
    }

    internal static class OpenVfxJsonHelpers
    {
        public static JsonValue FloatArrayToJson(float[] values)
        {
            var arr = JsonValue.CreateArray();
            if (values != null)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    arr.Add(JsonValue.FromFloat(values[i]));
                }
            }
            return arr;
        }

        public static float[] JsonToFloatArray(JsonValue val, int expectedLength)
        {
            if (val == null || val.Kind != JsonValueKind.Array || val.ArrayItems.Count < expectedLength)
            {
                return null;
            }

            var result = new float[expectedLength];
            for (int i = 0; i < expectedLength; i++)
            {
                result[i] = val[i].AsFloat(0f);
            }
            return result;
        }

        public static float[] EnsureLength(float[] values, int len, float fill)
        {
            var result = new float[len];
            for (int i = 0; i < len; i++)
            {
                result[i] = (values != null && i < values.Length) ? values[i] : fill;
            }
            return result;
        }

        public static JsonValue CurveToJson(List<float[]> keys)
        {
            var arr = JsonValue.CreateArray();
            if (keys != null)
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    var pair = JsonValue.CreateArray();
                    float t = keys[i] != null && keys[i].Length > 0 ? keys[i][0] : 0f;
                    float v = keys[i] != null && keys[i].Length > 1 ? keys[i][1] : 0f;
                    pair.Add(JsonValue.FromFloat(t));
                    pair.Add(JsonValue.FromFloat(v));
                    arr.Add(pair);
                }
            }
            return arr;
        }

        public static List<float[]> JsonToCurve(JsonValue val)
        {
            if (val == null || val.Kind != JsonValueKind.Array) return null;
            var list = new List<float[]>(val.ArrayItems.Count);
            for (int i = 0; i < val.ArrayItems.Count; i++)
            {
                JsonValue pair = val[i];
                if (pair.Kind == JsonValueKind.Array && pair.ArrayItems.Count >= 2)
                {
                    list.Add(new[] { pair[0].AsFloat(0f), pair[1].AsFloat(0f) });
                }
            }
            return list;
        }

        public static List<float[]> CloneCurve(List<float[]> curve)
        {
            if (curve == null) return null;
            var copy = new List<float[]>(curve.Count);
            for (int i = 0; i < curve.Count; i++)
            {
                copy.Add(curve[i] != null ? (float[])curve[i].Clone() : new[] { 0f, 0f });
            }
            return copy;
        }
    }

    public sealed class OpenVfxTextureSlotBinding
    {
        public string SemanticSlot { get; }
        public string[] UnityPropertyCandidates { get; }
        public string ToggleProperty { get; }
        public string Keyword { get; }

        public OpenVfxTextureSlotBinding(string semanticSlot, string[] unityPropertyCandidates, string toggleProperty = null, string keyword = null)
        {
            SemanticSlot = semanticSlot;
            UnityPropertyCandidates = unityPropertyCandidates;
            ToggleProperty = toggleProperty;
            Keyword = keyword;
        }
    }

    public sealed class OpenVfxParamBinding
    {
        public string SemanticName { get; }
        public string[] UnityPropertyCandidates { get; }
        public string KeywordWhenTrue { get; }

        public OpenVfxParamBinding(string semanticName, string[] unityPropertyCandidates, string keywordWhenTrue = null)
        {
            SemanticName = semanticName;
            UnityPropertyCandidates = unityPropertyCandidates;
            KeywordWhenTrue = keywordWhenTrue;
        }
    }

    public sealed class OpenVfxShaderContractInfo
    {
        public string ContractId { get; set; }
        public string UnityShaderName { get; set; }
        public string FallbackUnityShaderName { get; set; }
        public string UnrealNiagaraTemplate { get; set; }
        public string UnrealMaterialTemplate { get; set; }
        public string UnrealMaterialDomain { get; set; }
        public string UnrealShadingModel { get; set; }
        public string GodotNodeType { get; set; }
        public string GodotShaderType { get; set; }
        public string GodotMaterialTemplate { get; set; }
        public string DefaultBlendMode { get; set; }
        public string DefaultCullMode { get; set; }
        public string[] PrimaryColorProperties { get; set; }
        public string[] EmissionProperties { get; set; }
        public bool RequiresNormals { get; set; }
        public OpenVfxTextureSlotBinding[] TextureSlots { get; set; }
        public OpenVfxParamBinding[] ParamBindings { get; set; }
    }

    /// <summary>
    /// Semantic shader contract registry mapping engine-agnostic shaderContract IDs
    /// to all 8 Unity 6 VFXCore shaders plus Unreal Engine 5 & Godot 4 migration hints.
    /// </summary>
    public static class OpenVfxShaderRegistry
    {
        private static readonly List<OpenVfxShaderContractInfo> s_contracts;
        private static readonly Dictionary<string, OpenVfxShaderContractInfo> s_byContract;
        private static readonly Dictionary<string, OpenVfxShaderContractInfo> s_byUnityName;

        public static IReadOnlyList<OpenVfxShaderContractInfo> AllContracts => s_contracts;

        public static readonly string[] CoreEightContracts =
        {
            OpenVfxSchemaConstants.ContractFlowDissolve,
            OpenVfxSchemaConstants.ContractFresnelShield,
            OpenVfxSchemaConstants.ContractRibbonTrail,
            OpenVfxSchemaConstants.ContractHeatHaze,
            OpenVfxSchemaConstants.ContractCelMeshExplosion,
            OpenVfxSchemaConstants.ContractInkSlash,
            OpenVfxSchemaConstants.ContractCyberPolar,
            OpenVfxSchemaConstants.ContractGroundDecal
        };

        static OpenVfxShaderRegistry()
        {
            s_contracts = new List<OpenVfxShaderContractInfo>
            {
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractFlowDissolve,
                    UnityShaderName = "VFXCore/Uber Flow Dissolve",
                    FallbackUnityShaderName = "VFXCore/Uber Flow Dissolve",
                    UnrealNiagaraTemplate = "NS_OpenVFX_SpriteFlowDissolve",
                    UnrealMaterialTemplate = "M_OpenVFX_FlowDissolve",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_flow_dissolve.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_BaseColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("distort", new[] { "_DistortTex" }, "_UseDistortion", "_USE_DISTORTION"),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("mainScroll", new[] { "_MainScroll" }),
                        new OpenVfxParamBinding("useMainRAsAlpha", new[] { "_UseMainRAsAlpha" }),
                        new OpenVfxParamBinding("useDistortion", new[] { "_UseDistortion" }, "_USE_DISTORTION"),
                        new OpenVfxParamBinding("distortScroll", new[] { "_DistortScroll" }),
                        new OpenVfxParamBinding("distortStrength", new[] { "_DistortStrength" }),
                        new OpenVfxParamBinding("distortAffectDissolve", new[] { "_DistortAffectDissolve" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractFresnelShield,
                    UnityShaderName = "VFXCore/Mesh Fresnel Shield",
                    FallbackUnityShaderName = "VFXCore/Mesh Fresnel Shield",
                    UnrealNiagaraTemplate = "NS_OpenVFX_MeshFresnelShield",
                    UnrealMaterialTemplate = "M_OpenVFX_FresnelShield",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "MeshInstance3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_fresnel_shield.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_FresnelColor", "_CoreColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = true,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("flow", new[] { "_FlowTex" }),
                        new OpenVfxTextureSlotBinding("main", new[] { "_FlowTex" }),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("coreColor", new[] { "_CoreColor" }),
                        new OpenVfxParamBinding("fresnelPower", new[] { "_FresnelPower" }),
                        new OpenVfxParamBinding("fresnelBias", new[] { "_FresnelBias" }),
                        new OpenVfxParamBinding("invertFresnel", new[] { "_InvertFresnel" }),
                        new OpenVfxParamBinding("flowScroll", new[] { "_FlowScroll" }),
                        new OpenVfxParamBinding("flowLayer2Tiling", new[] { "_FlowLayer2Tiling" }),
                        new OpenVfxParamBinding("flowIntensity", new[] { "_FlowIntensity" }),
                        new OpenVfxParamBinding("flowColor", new[] { "_FlowColor" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useVertexWave", new[] { "_UseVertexWave" }, "_USE_VERTEX_WAVE"),
                        new OpenVfxParamBinding("vertexDispAmp", new[] { "_VertexWaveAmp" }),
                        new OpenVfxParamBinding("vertexWaveAmp", new[] { "_VertexWaveAmp" }),
                        new OpenVfxParamBinding("vertexWaveFreq", new[] { "_VertexWaveFreq" }),
                        new OpenVfxParamBinding("vertexWaveSpeed", new[] { "_VertexWaveSpeed" }),
                        new OpenVfxParamBinding("useDepthIntersection", new[] { "_UseDepthIntersection" }, "_USE_DEPTH_INTERSECTION"),
                        new OpenVfxParamBinding("intersectionDepth", new[] { "_IntersectionDepth" }),
                        new OpenVfxParamBinding("intersectionPower", new[] { "_IntersectionPower" }),
                        new OpenVfxParamBinding("intersectionColor", new[] { "_IntersectionColor" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractRibbonTrail,
                    UnityShaderName = "VFXCore/Ribbon Trail",
                    FallbackUnityShaderName = "VFXCore/Ribbon Trail",
                    UnrealNiagaraTemplate = "NS_OpenVFX_RibbonTrail",
                    UnrealMaterialTemplate = "M_OpenVFX_RibbonTrail",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_ribbon_trail.gdshader",
                    DefaultBlendMode = "additive",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_BaseColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("distort", new[] { "_DistortTex" }, "_UseDistortion", "_USE_DISTORTION"),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("mainScroll", new[] { "_MainScroll" }),
                        new OpenVfxParamBinding("useMainRAsAlpha", new[] { "_UseMainRAsAlpha" }),
                        new OpenVfxParamBinding("swapUvAxis", new[] { "_SwapUVAxis" }),
                        new OpenVfxParamBinding("flipTrailDir", new[] { "_FlipTrailDir" }),
                        new OpenVfxParamBinding("useDistortion", new[] { "_UseDistortion" }, "_USE_DISTORTION"),
                        new OpenVfxParamBinding("distortScroll", new[] { "_DistortScroll" }),
                        new OpenVfxParamBinding("distortStrength", new[] { "_DistortStrength" }),
                        new OpenVfxParamBinding("headFade", new[] { "_HeadFade" }),
                        new OpenVfxParamBinding("tailFade", new[] { "_TailFade" }),
                        new OpenVfxParamBinding("edgeFade", new[] { "_EdgeFade" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("tailDissolveStrength", new[] { "_TailDissolveStrength" }),
                        new OpenVfxParamBinding("tailDissolvePower", new[] { "_TailDissolvePower" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractHeatHaze,
                    UnityShaderName = "VFXCore/Distortion Heat Haze",
                    FallbackUnityShaderName = "VFXCore/Distortion Heat Haze",
                    UnrealNiagaraTemplate = "NS_OpenVFX_RefractionShell",
                    UnrealMaterialTemplate = "M_OpenVFX_HeatHaze",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_heat_haze.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_TintColor" },
                    EmissionProperties = Array.Empty<string>(),
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("distort", new[] { "_DistortTex" }),
                        new OpenVfxTextureSlotBinding("main", new[] { "_DistortTex" }),
                        new OpenVfxTextureSlotBinding("mask", new[] { "_MaskTex" })
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("isNormalMap", new[] { "_IsNormalMap" }, "_DISTORT_NORMAL_MAP"),
                        new OpenVfxParamBinding("distortScroll", new[] { "_DistortScroll" }),
                        new OpenVfxParamBinding("distortStrength", new[] { "_DistortStrength" }),
                        new OpenVfxParamBinding("useMaskRAsAlpha", new[] { "_UseMaskRAsAlpha" }),
                        new OpenVfxParamBinding("useRadialMask", new[] { "_UseRadialMask" }, "_USE_RADIAL_MASK"),
                        new OpenVfxParamBinding("radialSoftness", new[] { "_RadialSoftness" }),
                        new OpenVfxParamBinding("maskPower", new[] { "_MaskPower" }),
                        new OpenVfxParamBinding("depthAwareDistortion", new[] { "_DepthAwareDistortion" }, "_DEPTH_AWARE_DISTORTION"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" }),
                        new OpenVfxParamBinding("tintAmount", new[] { "_TintAmount" }),
                        new OpenVfxParamBinding("chromaticOffset", new[] { "_ChromaticAberration" }),
                        new OpenVfxParamBinding("chromaticAberration", new[] { "_ChromaticAberration" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractCelMeshExplosion,
                    UnityShaderName = "VFXCore/Stylized Cel Explosion",
                    FallbackUnityShaderName = "VFXCore/Uber Flow Dissolve",
                    UnrealNiagaraTemplate = "NS_OpenVFX_MeshBurst",
                    UnrealMaterialTemplate = "M_OpenVFX_CelExplosion",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_cel_explosion.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "back",
                    PrimaryColorProperties = new[] { "_MidColor", "_HighlightColor", "_BaseColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = true,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("disp", new[] { "_DispTex" }, "_UseVertexDisp", "_USE_VERTEX_DISP"),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("celBands", new[] { "_CelBands", "_BandCount" }),
                        new OpenVfxParamBinding("bandSharpness", new[] { "_BandSharpness" }),
                        new OpenVfxParamBinding("shadowThreshold", new[] { "_ShadowThreshold" }),
                        new OpenVfxParamBinding("highlightThreshold", new[] { "_HighlightThreshold" }),
                        new OpenVfxParamBinding("lightToViewBlend", new[] { "_LightToViewBlend" }),
                        new OpenVfxParamBinding("mainLightTint", new[] { "_MainLightTint" }),
                        new OpenVfxParamBinding("highlightColor", new[] { "_HighlightColor" }),
                        new OpenVfxParamBinding("midColor", new[] { "_MidColor" }),
                        new OpenVfxParamBinding("shadowColor", new[] { "_ShadowColor" }),
                        new OpenVfxParamBinding("mainScroll", new[] { "_MainScroll" }),
                        new OpenVfxParamBinding("detailShadeStrength", new[] { "_DetailShadeStrength" }),
                        new OpenVfxParamBinding("dispShadeInfluence", new[] { "_DispShadeInfluence" }),
                        new OpenVfxParamBinding("useVertexDisp", new[] { "_UseVertexDisp" }, "_USE_VERTEX_DISP"),
                        new OpenVfxParamBinding("vertexDispAmp", new[] { "_DispAmp", "_VertexDispAmp", "_VertexWaveAmp" }),
                        new OpenVfxParamBinding("vertexDispFreq", new[] { "_DispFreq", "_VertexDispFreq", "_VertexWaveFreq" }),
                        new OpenVfxParamBinding("vertexDispSpeed", new[] { "_DispSpeed", "_VertexDispSpeed", "_VertexWaveSpeed" }),
                        new OpenVfxParamBinding("dispScroll", new[] { "_DispScroll" }),
                        new OpenVfxParamBinding("dispTexWeight", new[] { "_DispTexWeight" }),
                        new OpenVfxParamBinding("dispBias", new[] { "_DispBias" }),
                        new OpenVfxParamBinding("rimOutlineColor", new[] { "_RimOutlineColor", "_OutlineColor" }),
                        new OpenVfxParamBinding("rimThreshold", new[] { "_RimThreshold" }),
                        new OpenVfxParamBinding("outlineWidth", new[] { "_RimOutlineWidth", "_OutlineWidth" }),
                        new OpenVfxParamBinding("rimPower", new[] { "_RimPower" }),
                        new OpenVfxParamBinding("rimSharpness", new[] { "_RimSharpness" }),
                        new OpenVfxParamBinding("rimStrength", new[] { "_RimStrength" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_DissolveAmount", "_AlphaCutoff" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("alphaClip", new[] { "_AlphaClip" }, "_ALPHACLIP_ON"),
                        new OpenVfxParamBinding("alphaCutoff", new[] { "_AlphaCutoff" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useCyberScanline", new[] { "_UseCyberScanline" }, "_USE_CYBER_SCANLINE"),
                        new OpenVfxParamBinding("scanlineFreq", new[] { "_ScanlineFreq" }),
                        new OpenVfxParamBinding("scanlineIntensity", new[] { "_ScanlineIntensity" }),
                        new OpenVfxParamBinding("glitchStrength", new[] { "_GlitchStrength" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractInkSlash,
                    UnityShaderName = "VFXCore/Stylized Ink Slash",
                    FallbackUnityShaderName = "VFXCore/Ribbon Trail",
                    UnrealNiagaraTemplate = "NS_OpenVFX_InkSlashRibbon",
                    UnrealMaterialTemplate = "M_OpenVFX_InkSlash",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_ink_slash.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_InkColor", "_BaseColor" },
                    EmissionProperties = new[] { "_AccentIntensity", "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("streak", new[] { "_StreakTex" }),
                        new OpenVfxTextureSlotBinding("distort", new[] { "_DistortTex" }, "_UseDistortion", "_USE_DISTORTION"),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("inkColor", new[] { "_InkColor", "_BaseColor" }),
                        new OpenVfxParamBinding("mainScroll", new[] { "_MainScroll" }),
                        new OpenVfxParamBinding("useMainRAsAlpha", new[] { "_UseMainRAsAlpha" }),
                        new OpenVfxParamBinding("swapUvAxis", new[] { "_SwapUVAxis" }),
                        new OpenVfxParamBinding("flipTrailDir", new[] { "_FlipTrailDir" }),
                        new OpenVfxParamBinding("inkRimGlowColor", new[] { "_InkRimGlowColor" }),
                        new OpenVfxParamBinding("inkRimGlow", new[] { "_InkRimGlowIntensity", "_InkRimGlow" }),
                        new OpenVfxParamBinding("outlineWidth", new[] { "_InkRimWidth", "_EdgeWidth" }),
                        new OpenVfxParamBinding("accentColor", new[] { "_AccentColor", "_EdgeColor" }),
                        new OpenVfxParamBinding("accentIntensity", new[] { "_AccentIntensity" }),
                        new OpenVfxParamBinding("accentSpinePos", new[] { "_AccentSpinePos" }),
                        new OpenVfxParamBinding("accentSpineWidth", new[] { "_AccentSpineWidth" }),
                        new OpenVfxParamBinding("accentEdgeWeight", new[] { "_AccentEdgeWeight" }),
                        new OpenVfxParamBinding("accentThreshold", new[] { "_AccentThreshold" }),
                        new OpenVfxParamBinding("streakScroll", new[] { "_StreakScroll" }),
                        new OpenVfxParamBinding("streakStrength", new[] { "_StreakStrength" }),
                        new OpenVfxParamBinding("tailDryBrush", new[] { "_TailDryBrush" }),
                        new OpenVfxParamBinding("headFade", new[] { "_HeadFade" }),
                        new OpenVfxParamBinding("tailFade", new[] { "_TailFade" }),
                        new OpenVfxParamBinding("edgeCutoff", new[] { "_EdgeCutoff" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_CutoffThreshold", "_EdgeCutoff", "_DissolveAmount" }),
                        new OpenVfxParamBinding("cutoffThreshold", new[] { "_CutoffThreshold" }),
                        new OpenVfxParamBinding("inkSharpness", new[] { "_InkSharpness" }),
                        new OpenVfxParamBinding("useDistortion", new[] { "_UseDistortion" }, "_USE_DISTORTION"),
                        new OpenVfxParamBinding("distortScroll", new[] { "_DistortScroll" }),
                        new OpenVfxParamBinding("distortStrength", new[] { "_DistortStrength" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractCyberPolar,
                    UnityShaderName = "VFXCore/Stylized Cyber Polar",
                    FallbackUnityShaderName = "VFXCore/Uber Flow Dissolve",
                    UnrealNiagaraTemplate = "NS_OpenVFX_CyberPolarBurst",
                    UnrealMaterialTemplate = "M_OpenVFX_CyberPolar",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_cyber_polar.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_BaseColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("mainScroll", new[] { "_MainScroll" }),
                        new OpenVfxParamBinding("useMainRAsAlpha", new[] { "_UseMainRAsAlpha" }),
                        new OpenVfxParamBinding("backplateColor", new[] { "_BackplateColor" }),
                        new OpenVfxParamBinding("backplateStrength", new[] { "_BackplateStrength" }),
                        new OpenVfxParamBinding("usePolarUv", new[] { "_UsePolarUV" }, "_USE_POLAR_UV"),
                        new OpenVfxParamBinding("polarCenter", new[] { "_PolarCenter" }),
                        new OpenVfxParamBinding("polarRadialScale", new[] { "_PolarRadialScale" }),
                        new OpenVfxParamBinding("polarAngularScale", new[] { "_PolarAngularScale" }),
                        new OpenVfxParamBinding("polarScroll", new[] { "_PolarScroll" }),
                        new OpenVfxParamBinding("innerRadius", new[] { "_InnerRadius" }),
                        new OpenVfxParamBinding("outerRadius", new[] { "_OuterRadius" }),
                        new OpenVfxParamBinding("radialEdgeSoftness", new[] { "_RadialEdgeSoftness" }),
                        new OpenVfxParamBinding("useScanlines", new[] { "_UseScanlines" }, "_USE_SCANLINES"),
                        new OpenVfxParamBinding("scanlineFreq", new[] { "_ScanlineFreq" }),
                        new OpenVfxParamBinding("scanlineSpeed", new[] { "_ScanlineSpeed" }),
                        new OpenVfxParamBinding("scanlineIntensity", new[] { "_ScanlineIntensity" }),
                        new OpenVfxParamBinding("scanlineRadialMode", new[] { "_ScanlineRadialMode" }),
                        new OpenVfxParamBinding("useGlitch", new[] { "_UseGlitch" }, "_USE_GLITCH"),
                        new OpenVfxParamBinding("chromaticOffset", new[] { "_ChromaticOffset" }),
                        new OpenVfxParamBinding("glitchStrength", new[] { "_GlitchStrength" }),
                        new OpenVfxParamBinding("glitchFrequency", new[] { "_GlitchFrequency" }),
                        new OpenVfxParamBinding("glitchSpeed", new[] { "_GlitchSpeed" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("dissolveScroll", new[] { "_DissolveScroll" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveAmount", new[] { "_DissolveAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" }),
                        new OpenVfxParamBinding("useSoftParticles", new[] { "_UseSoftParticles" }, "_SOFT_PARTICLES"),
                        new OpenVfxParamBinding("softParticleFade", new[] { "_SoftParticleFade" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractGroundDecal,
                    UnityShaderName = "VFXCore/URP Decal Ground Impact",
                    FallbackUnityShaderName = "VFXCore/Uber Flow Dissolve",
                    UnrealNiagaraTemplate = "NS_OpenVFX_DeferredDecal",
                    UnrealMaterialTemplate = "M_OpenVFX_GroundDecal",
                    UnrealMaterialDomain = "DeferredDecal",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "Decal",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_ground_decal.gdshader",
                    DefaultBlendMode = "alpha",
                    DefaultCullMode = "front",
                    PrimaryColorProperties = new[] { "_CraterTint", "_BaseColor" },
                    EmissionProperties = new[] { "_EmissiveIntensity", "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("crack", new[] { "_CrackTex" }),
                        new OpenVfxTextureSlotBinding("dissolve", new[] { "_DissolveTex" }, "_UseDissolve", "_USE_DISSOLVE"),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("craterTint", new[] { "_CraterTint" }),
                        new OpenVfxParamBinding("craterContrast", new[] { "_CraterContrast" }),
                        new OpenVfxParamBinding("useMainRAsAlpha", new[] { "_UseMainRAsAlpha" }),
                        new OpenVfxParamBinding("crackScroll", new[] { "_CrackScroll" }),
                        new OpenVfxParamBinding("emissiveColor", new[] { "_EmissiveColor" }),
                        new OpenVfxParamBinding("crackThreshold", new[] { "_CrackThreshold" }),
                        new OpenVfxParamBinding("crackSoftness", new[] { "_CrackSoftness" }),
                        new OpenVfxParamBinding("pulseSpeed", new[] { "_PulseSpeed" }),
                        new OpenVfxParamBinding("pulseAmplitude", new[] { "_PulseAmplitude" }),
                        new OpenVfxParamBinding("coolDownProgress", new[] { "_CoolDownProgress" }),
                        new OpenVfxParamBinding("radialRadius", new[] { "_RadialRadius" }),
                        new OpenVfxParamBinding("radialSoftness", new[] { "_RadialSoftness" }),
                        new OpenVfxParamBinding("verticalFade", new[] { "_VerticalFade" }),
                        new OpenVfxParamBinding("useSlopeFade", new[] { "_UseSlopeFade" }, "_USE_SLOPE_FADE"),
                        new OpenVfxParamBinding("slopeCutoff", new[] { "_SlopeCutoff" }),
                        new OpenVfxParamBinding("slopeSoftness", new[] { "_SlopeSoftness" }),
                        new OpenVfxParamBinding("useDissolve", new[] { "_UseDissolve" }, "_USE_DISSOLVE"),
                        new OpenVfxParamBinding("fadeAmount", new[] { "_FadeAmount" }),
                        new OpenVfxParamBinding("cutoff", new[] { "_FadeAmount" }),
                        new OpenVfxParamBinding("dissolveSoftness", new[] { "_DissolveSoftness" }),
                        new OpenVfxParamBinding("edgeWidth", new[] { "_EdgeWidth" }),
                        new OpenVfxParamBinding("edgeColor", new[] { "_EdgeColor" }),
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutRowCount", new[] { "_LutRowCount" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" })
                    }
                },
                new OpenVfxShaderContractInfo
                {
                    ContractId = OpenVfxSchemaConstants.ContractGpuVfxSwarm,
                    UnityShaderName = "VFXCore/Uber Flow Dissolve",
                    FallbackUnityShaderName = "VFXCore/Uber Flow Dissolve",
                    UnrealNiagaraTemplate = "NS_OpenVFX_GpuSwarm",
                    UnrealMaterialTemplate = "M_OpenVFX_GpuSwarm",
                    UnrealMaterialDomain = "Surface",
                    UnrealShadingModel = "Unlit",
                    GodotNodeType = "GPUParticles3D",
                    GodotShaderType = "spatial",
                    GodotMaterialTemplate = "openvfx_gpu_swarm.gdshader",
                    DefaultBlendMode = "additive",
                    DefaultCullMode = "off",
                    PrimaryColorProperties = new[] { "_BaseColor" },
                    EmissionProperties = new[] { "_EmissionIntensity" },
                    RequiresNormals = false,
                    TextureSlots = new[]
                    {
                        new OpenVfxTextureSlotBinding("main", new[] { "_MainTex" }),
                        new OpenVfxTextureSlotBinding("lut", new[] { "_LutTex" }, "_UseLut", "_USE_LUT")
                    },
                    ParamBindings = new[]
                    {
                        new OpenVfxParamBinding("useLut", new[] { "_UseLut" }, "_USE_LUT"),
                        new OpenVfxParamBinding("lutRow", new[] { "_LutRow" }),
                        new OpenVfxParamBinding("lutPower", new[] { "_LutPower" })
                    }
                }
            };

            s_byContract = new Dictionary<string, OpenVfxShaderContractInfo>(StringComparer.OrdinalIgnoreCase);
            s_byUnityName = new Dictionary<string, OpenVfxShaderContractInfo>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < s_contracts.Count; i++)
            {
                OpenVfxShaderContractInfo info = s_contracts[i];
                s_byContract[info.ContractId] = info;

                // Keep first registration for canonical unity shader name (so flow_dissolve owns Uber Flow Dissolve)
                if (!s_byUnityName.ContainsKey(info.UnityShaderName))
                {
                    s_byUnityName[info.UnityShaderName] = info;
                }
            }
        }

        public static bool TryGetByContract(string contractId, out OpenVfxShaderContractInfo info)
        {
            if (string.IsNullOrWhiteSpace(contractId))
            {
                info = null;
                return false;
            }
            return s_byContract.TryGetValue(contractId.Trim(), out info);
        }

        public static bool TryGetByUnityShaderName(string unityShaderName, out OpenVfxShaderContractInfo info)
        {
            if (string.IsNullOrWhiteSpace(unityShaderName))
            {
                info = null;
                return false;
            }
            return s_byUnityName.TryGetValue(unityShaderName.Trim(), out info);
        }

        public static string ResolveUnityShaderName(string contractId, OpenVfxEngineHints hints = null)
        {
            if (hints != null && hints.Unity != null && hints.Unity.ShaderMapOverride != null &&
                !string.IsNullOrEmpty(contractId) &&
                hints.Unity.ShaderMapOverride.TryGetValue(contractId, out string overridden) &&
                !string.IsNullOrWhiteSpace(overridden))
            {
                return overridden.Trim();
            }

            if (TryGetByContract(contractId, out var info))
            {
                return info.UnityShaderName;
            }

            return "VFXCore/Uber Flow Dissolve";
        }

        public static OpenVfxEngineHints BuildDefaultEngineHints(OpenVfxSpec spec)
        {
            var hints = new OpenVfxEngineHints
            {
                Unity = new OpenVfxUnityHints
                {
                    RenderPipeline = "URP17"
                },
                Unreal = new OpenVfxUnrealHints(),
                Godot = new OpenVfxGodotHints()
            };

            if (spec == null)
            {
                return hints;
            }

            bool is2D = string.Equals(spec.Dimension, "2D", StringComparison.OrdinalIgnoreCase);
            if (is2D)
            {
                hints.Godot.NodeType = "GPUParticles2D";
                hints.Godot.ShaderType = "canvas_item";
                hints.Godot.CanvasItemMode = "blend_mix";
            }

            bool hasPrimary = false;
            bool hasGpuSwarm = false;
            for (int i = 0; i < spec.Materials.Count; i++)
            {
                string contract = spec.Materials[i].ShaderContract;
                if (TryGetByContract(contract, out var info))
                {
                    hints.Unreal.ShaderContractMap[contract] = info.UnrealMaterialTemplate;
                    hints.Godot.ShaderContractMap[contract] = info.GodotMaterialTemplate;
                    if (!hasPrimary)
                    {
                        hints.Unreal.NiagaraTemplate = info.UnrealNiagaraTemplate;
                        hints.Unreal.MaterialDomain = info.UnrealMaterialDomain;
                        hints.Unreal.ShadingModel = info.UnrealShadingModel;
                        if (!is2D)
                        {
                            hints.Godot.NodeType = info.GodotNodeType;
                            hints.Godot.ShaderType = info.GodotShaderType;
                        }
                        hasPrimary = true;
                    }
                    if (string.Equals(contract, OpenVfxSchemaConstants.ContractGpuVfxSwarm, StringComparison.OrdinalIgnoreCase))
                    {
                        hasGpuSwarm = true;
                    }
                }
            }

            if (hasGpuSwarm)
            {
                hints.Unity.UseVfxGraph = true;
            }

            return hints;
        }
    }

    public sealed class OpenVfxStylePresetDefinition
    {
        public string StyleId { get; set; }
        public string DisplayName { get; set; }
        public float EmissionMultiplier { get; set; } = 1.0f;
        public float? DefaultCelBands { get; set; }
        public float? DefaultBandSharpness { get; set; }
        public float? DefaultDissolveSoftness { get; set; }
        public float? DefaultOutlineWidth { get; set; }
        public float? DefaultRimThreshold { get; set; }
        public float[] DefaultRimOutlineColor { get; set; }
        public float[] ColorTintMultiplier { get; set; }
        public string PreferredBlendModeForAlpha { get; set; }
        public SortedDictionary<string, JsonValue> ExtraParams { get; set; } = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Multi-style profile override engine supporting anime_cel, ink_wash, cyber_glitch, stylized_pbr.
    /// Demonstrates compiling one declarative spec into 4 distinct visual styles without mutating the source spec.
    /// </summary>
    public static class OpenVfxStylePresets
    {
        private static readonly Dictionary<string, OpenVfxStylePresetDefinition> s_presets;

        public static IReadOnlyDictionary<string, OpenVfxStylePresetDefinition> Presets => s_presets;

        static OpenVfxStylePresets()
        {
            s_presets = new Dictionary<string, OpenVfxStylePresetDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                [OpenVfxSchemaConstants.StyleAnimeCel] = new OpenVfxStylePresetDefinition
                {
                    StyleId = OpenVfxSchemaConstants.StyleAnimeCel,
                    DisplayName = "Anime Cel (Hard-Edge Stylized)",
                    EmissionMultiplier = 1.15f,
                    DefaultCelBands = 3f,
                    DefaultBandSharpness = 0.025f,
                    DefaultDissolveSoftness = 0.025f,
                    DefaultOutlineWidth = 0.06f,
                    DefaultRimThreshold = 0.56f,
                    DefaultRimOutlineColor = new[] { 0.08f, 0.04f, 0.06f, 1.0f },
                    ColorTintMultiplier = new[] { 1.05f, 1.02f, 1.0f, 1.0f },
                    PreferredBlendModeForAlpha = "alpha",
                    ExtraParams = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal)
                    {
                        ["celBands"] = JsonValue.FromFloat(3f),
                        ["bandSharpness"] = JsonValue.FromFloat(0.025f),
                        ["outlineWidth"] = JsonValue.FromFloat(0.06f),
                        ["rimThreshold"] = JsonValue.FromFloat(0.56f)
                    }
                },
                [OpenVfxSchemaConstants.StyleInkWash] = new OpenVfxStylePresetDefinition
                {
                    StyleId = OpenVfxSchemaConstants.StyleInkWash,
                    DisplayName = "Chinese Ink Wash (Guofeng Shuimo)",
                    EmissionMultiplier = 0.92f,
                    DefaultCelBands = 2f,
                    DefaultBandSharpness = 0.018f,
                    DefaultDissolveSoftness = 0.015f,
                    DefaultOutlineWidth = 0.085f,
                    DefaultRimThreshold = 0.48f,
                    DefaultRimOutlineColor = new[] { 0.01f, 0.015f, 0.02f, 1.0f },
                    ColorTintMultiplier = new[] { 0.16f, 0.18f, 0.22f, 1.0f },
                    PreferredBlendModeForAlpha = "alpha",
                    ExtraParams = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal)
                    {
                        ["inkSharpness"] = JsonValue.FromFloat(0.02f),
                        ["inkRimGlow"] = JsonValue.FromFloat(0.35f),
                        ["accentColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 3.4f, 0.24f, 0.08f, 1.0f }),
                        ["outlineWidth"] = JsonValue.FromFloat(0.085f),
                        ["rimThreshold"] = JsonValue.FromFloat(0.48f)
                    }
                },
                [OpenVfxSchemaConstants.StyleCyberGlitch] = new OpenVfxStylePresetDefinition
                {
                    StyleId = OpenVfxSchemaConstants.StyleCyberGlitch,
                    DisplayName = "Cyberpunk Glitch (Polar & Chromatic)",
                    EmissionMultiplier = 1.05f,
                    DefaultCelBands = 4f,
                    DefaultBandSharpness = 0.035f,
                    DefaultDissolveSoftness = 0.030f,
                    DefaultOutlineWidth = 0.045f,
                    DefaultRimThreshold = 0.62f,
                    DefaultRimOutlineColor = new[] { 0.18f, 1.85f, 2.40f, 1.0f },
                    ColorTintMultiplier = new[] { 0.55f, 1.05f, 1.25f, 1.0f },
                    PreferredBlendModeForAlpha = "alpha",
                    ExtraParams = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal)
                    {
                        ["usePolarUv"] = JsonValue.FromBool(true),
                        ["scanlineFreq"] = JsonValue.FromFloat(44f),
                        ["scanlineIntensity"] = JsonValue.FromFloat(0.55f),
                        ["chromaticOffset"] = JsonValue.FromFloat(0.014f),
                        ["glitchStrength"] = JsonValue.FromFloat(0.46f),
                        ["rimThreshold"] = JsonValue.FromFloat(0.62f)
                    }
                },
                [OpenVfxSchemaConstants.StyleStylizedPbr] = new OpenVfxStylePresetDefinition
                {
                    StyleId = OpenVfxSchemaConstants.StyleStylizedPbr,
                    DisplayName = "Stylized PBR (Balanced Next-Gen)",
                    EmissionMultiplier = 1.0f,
                    DefaultCelBands = 4f,
                    DefaultBandSharpness = 0.12f,
                    DefaultDissolveSoftness = 0.10f,
                    DefaultOutlineWidth = 0.02f,
                    DefaultRimThreshold = 0.64f,
                    DefaultRimOutlineColor = new[] { 0.2f, 0.2f, 0.25f, 0.5f },
                    ColorTintMultiplier = new[] { 1.0f, 1.0f, 1.0f, 1.0f },
                    PreferredBlendModeForAlpha = null,
                    ExtraParams = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal)
                }
            };
        }

        public static bool IsSupportedStyle(string styleProfile)
        {
            return !string.IsNullOrWhiteSpace(styleProfile) && s_presets.ContainsKey(styleProfile.Trim());
        }

        public static bool TryGetPreset(string styleProfile, out OpenVfxStylePresetDefinition preset)
        {
            if (string.IsNullOrWhiteSpace(styleProfile))
            {
                preset = null;
                return false;
            }
            return s_presets.TryGetValue(styleProfile.Trim(), out preset);
        }

        /// <summary>
        /// Returns a new material spec with style preset defaults and per-material styleOverrides applied.
        /// Never mutates the input material.
        /// </summary>
        public static OpenVfxMaterialSpec ApplyStyleToMaterial(OpenVfxMaterialSpec source, string styleProfile)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            OpenVfxMaterialSpec result = source.DeepClone();

            if (string.IsNullOrWhiteSpace(styleProfile) || !TryGetPreset(styleProfile, out var preset))
            {
                return result;
            }

            bool isCelMesh = string.Equals(result.ShaderContract, OpenVfxSchemaConstants.ContractCelMeshExplosion, StringComparison.OrdinalIgnoreCase);
            bool isFlowDissolve = string.Equals(result.ShaderContract, OpenVfxSchemaConstants.ContractFlowDissolve, StringComparison.OrdinalIgnoreCase);
            string matIdLower = (result.Id ?? string.Empty).ToLowerInvariant();
            bool isSmokeMat = matIdLower.Contains("smoke") || matIdLower.Contains("ash") || matIdLower.Contains("cloud");
            bool isSparkMat = matIdLower.Contains("spark") || matIdLower.Contains("shard") || matIdLower.Contains("ember");

            // 1. Apply emission multiplier
            float baseEmission = result.EmissionIntensity ?? 1.0f;
            result.EmissionIntensity = Math.Max(0f, baseEmission * preset.EmissionMultiplier);

            // 2. Apply color tint multiplier (preserving alpha)
            if (preset.ColorTintMultiplier != null && preset.ColorTintMultiplier.Length == 4)
            {
                float[] tint = result.ColorTint != null && result.ColorTint.Length == 4
                    ? (float[])result.ColorTint.Clone()
                    : new[] { 1f, 1f, 1f, 1f };

                tint[0] *= preset.ColorTintMultiplier[0];
                tint[1] *= preset.ColorTintMultiplier[1];
                tint[2] *= preset.ColorTintMultiplier[2];
                tint[3] = Math.Max(0f, Math.Min(1f, tint[3] * preset.ColorTintMultiplier[3]));
                result.ColorTint = tint;
            }

            // 3. Apply style-driven blend mode adjustment when non-destructive
            // Solid cel volumes (cel_mesh_explosion) must NEVER be forced to additive; keep alpha to prevent overexposure!
            if (!string.IsNullOrEmpty(preset.PreferredBlendModeForAlpha) &&
                !string.Equals(result.ShaderContract, OpenVfxSchemaConstants.ContractHeatHaze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(result.ShaderContract, OpenVfxSchemaConstants.ContractGroundDecal, StringComparison.OrdinalIgnoreCase))
            {
                if (isCelMesh)
                {
                    result.BlendMode = "alpha";
                }
                else if (string.Equals(preset.StyleId, OpenVfxSchemaConstants.StyleInkWash, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(preset.StyleId, OpenVfxSchemaConstants.StyleAnimeCel, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(result.BlendMode, "additive", StringComparison.OrdinalIgnoreCase))
                    {
                        result.BlendMode = preset.PreferredBlendModeForAlpha;
                    }
                }
                else if (string.Equals(preset.StyleId, OpenVfxSchemaConstants.StyleCyberGlitch, StringComparison.OrdinalIgnoreCase))
                {
                    // Only optional additive on spark/glow flow_dissolve particles; keep solid volumes alpha
                    if (isFlowDissolve && isSparkMat && string.Equals(result.BlendMode, "alpha", StringComparison.OrdinalIgnoreCase))
                    {
                        result.BlendMode = "additive";
                    }
                }
            }

            // 4. Inject preset numeric/color defaults into params
            if (preset.DefaultDissolveSoftness.HasValue)
            {
                result.Params["dissolveSoftness"] = JsonValue.FromFloat(preset.DefaultDissolveSoftness.Value);
            }
            if (preset.DefaultCelBands.HasValue)
            {
                result.Params["celBands"] = JsonValue.FromFloat(preset.DefaultCelBands.Value);
            }
            if (preset.DefaultBandSharpness.HasValue)
            {
                result.Params["bandSharpness"] = JsonValue.FromFloat(preset.DefaultBandSharpness.Value);
            }
            if (preset.DefaultOutlineWidth.HasValue)
            {
                result.Params["outlineWidth"] = JsonValue.FromFloat(preset.DefaultOutlineWidth.Value);
            }
            if (preset.DefaultRimThreshold.HasValue)
            {
                result.Params["rimThreshold"] = JsonValue.FromFloat(preset.DefaultRimThreshold.Value);
            }
            else if (preset.DefaultOutlineWidth.HasValue)
            {
                float mappedRim = Math.Max(0.35f, Math.Min(0.72f, 0.68f - preset.DefaultOutlineWidth.Value * 2.2f));
                result.Params["rimThreshold"] = JsonValue.FromFloat(mappedRim);
            }
            if (preset.DefaultRimOutlineColor != null && preset.DefaultRimOutlineColor.Length == 4)
            {
                result.Params["rimOutlineColor"] = OpenVfxJsonHelpers.FloatArrayToJson(preset.DefaultRimOutlineColor);
            }
            foreach (var kv in preset.ExtraParams)
            {
                result.Params[kv.Key] = kv.Value.DeepClone();
            }

            // 4b. Contract-aware full palette & shader feature remapping for vivid, zero-overexposure style swaps
            if (string.Equals(preset.StyleId, OpenVfxSchemaConstants.StyleCyberGlitch, StringComparison.OrdinalIgnoreCase))
            {
                if (isCelMesh)
                {
                    result.BlendMode = "alpha";
                    result.EmissionIntensity = Math.Min(result.EmissionIntensity ?? 1.05f, 1.08f);

                    if (isSmokeMat)
                    {
                        // Deep dark cyber-obsidian smoke shells with electric cyan rim & stepped scanlines
                        float[] smokeMid = { 0.16f, 0.18f, 0.36f, 1.0f };
                        result.ColorTint = smokeMid;
                        result.Params["highlightColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.24f, 1.45f, 2.05f, 1.0f });
                        result.Params["midColor"] = OpenVfxJsonHelpers.FloatArrayToJson(smokeMid);
                        result.Params["shadowColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.03f, 0.025f, 0.11f, 1.0f });
                        result.Params["rimOutlineColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.18f, 1.85f, 2.40f, 1.0f });
                        result.Params["edgeColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 2.60f, 0.25f, 1.85f, 1.0f });
                        result.Params["rimThreshold"] = JsonValue.FromFloat(0.62f);
                        result.Params["rimStrength"] = JsonValue.FromFloat(0.88f);
                        result.Params["useCyberScanline"] = JsonValue.FromBool(true);
                        result.Params["scanlineFreq"] = JsonValue.FromFloat(46f);
                        result.Params["scanlineIntensity"] = JsonValue.FromFloat(0.60f);
                        result.Params["glitchStrength"] = JsonValue.FromFloat(0.50f);
                    }
                    else
                    {
                        // Electric cyan -> neon magenta -> deep cyber indigo 3-tone core + scanlines
                        float[] coreMid = { 0.95f, 0.14f, 0.72f, 1.0f };
                        result.ColorTint = coreMid;
                        result.Params["highlightColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.35f, 2.15f, 2.75f, 1.0f });
                        result.Params["midColor"] = OpenVfxJsonHelpers.FloatArrayToJson(coreMid);
                        result.Params["shadowColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.04f, 0.03f, 0.14f, 1.0f });
                        result.Params["rimOutlineColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.18f, 1.85f, 2.40f, 1.0f });
                        result.Params["edgeColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 2.60f, 0.25f, 1.85f, 1.0f });
                        result.Params["rimThreshold"] = JsonValue.FromFloat(0.62f);
                        result.Params["rimStrength"] = JsonValue.FromFloat(0.86f);
                        result.Params["useCyberScanline"] = JsonValue.FromBool(true);
                        result.Params["scanlineFreq"] = JsonValue.FromFloat(42f);
                        result.Params["scanlineIntensity"] = JsonValue.FromFloat(0.55f);
                        result.Params["glitchStrength"] = JsonValue.FromFloat(0.48f);
                    }
                }
                else if (isFlowDissolve)
                {
                    // Remap ground burst ring & spark shards to electric cyan / neon violet (eliminates yellow mismatch)
                    if (isSparkMat)
                    {
                        result.ColorTint = new[] { 0.95f, 0.18f, 0.92f, 1.0f };
                        result.EmissionIntensity = 2.0f;
                    }
                    else
                    {
                        result.ColorTint = new[] { 0.10f, 0.92f, 1.00f, 1.0f };
                        result.EmissionIntensity = 1.65f;
                    }
                }
            }
            else if (string.Equals(preset.StyleId, OpenVfxSchemaConstants.StyleInkWash, StringComparison.OrdinalIgnoreCase))
            {
                if (isCelMesh)
                {
                    result.BlendMode = "alpha";
                    result.EmissionIntensity = 0.96f;

                    // Authentic Guofeng Sumi-e 3-tone palette: Xuan paper warm white -> rich ink gray -> pine-soot black + cinnabar ember edge
                    float[] inkMid = isSmokeMat ? new[] { 0.18f, 0.20f, 0.24f, 1.0f } : new[] { 0.15f, 0.17f, 0.21f, 1.0f };
                    result.ColorTint = inkMid;
                    result.Params["highlightColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.93f, 0.91f, 0.85f, 1.0f });
                    result.Params["midColor"] = OpenVfxJsonHelpers.FloatArrayToJson(inkMid);
                    result.Params["shadowColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.02f, 0.025f, 0.035f, 1.0f });
                    result.Params["rimOutlineColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 0.01f, 0.015f, 0.02f, 1.0f });
                    result.Params["edgeColor"] = OpenVfxJsonHelpers.FloatArrayToJson(new[] { 3.40f, 0.24f, 0.08f, 1.0f });
                    result.Params["rimThreshold"] = JsonValue.FromFloat(0.48f);
                    result.Params["rimStrength"] = JsonValue.FromFloat(0.96f);
                    result.Params["useCyberScanline"] = JsonValue.FromBool(false);
                    if (!isSmokeMat)
                    {
                        // Give ink-wash core a bolder cinnabar scorch edge during dissolve
                        result.Params["edgeWidth"] = JsonValue.FromFloat(0.10f);
                    }
                }
                else if (isFlowDissolve)
                {
                    // Ground shock ring -> pitch sumi-e ink; spark shards -> vivid vermilion cinnabar accents!
                    if (isSparkMat)
                    {
                        result.ColorTint = new[] { 1.00f, 0.18f, 0.06f, 1.0f };
                        result.EmissionIntensity = 2.6f;
                    }
                    else
                    {
                        result.ColorTint = new[] { 0.04f, 0.045f, 0.06f, 1.0f };
                        result.EmissionIntensity = 0.90f;
                    }
                }
            }

            // 5. Merge per-material explicit styleOverrides[styleProfile] (author overrides win!)
            if (source.StyleOverrides != null &&
                source.StyleOverrides.TryGetValue(preset.StyleId, out JsonValue matOverride) &&
                matOverride != null && matOverride.Kind == JsonValueKind.Object)
            {
                ApplyMaterialOverrideObject(result, matOverride);
            }

            return result;
        }

        /// <summary>
        /// Returns a new OpenVfxSpec compiled for a target style profile without mutating the source spec.
        /// </summary>
        public static OpenVfxSpec ApplyStyleToSpec(OpenVfxSpec source, string styleProfile)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(styleProfile))
            {
                return source.DeepClone();
            }

            if (!TryGetPreset(styleProfile, out var preset))
            {
                throw new ArgumentException(
                    $"Unsupported OpenVFX style profile '{styleProfile}'. Supported: {string.Join(", ", OpenVfxSchemaConstants.AllStyles)}.",
                    nameof(styleProfile));
            }

            OpenVfxSpec copy = source.DeepClone();
            copy.StyleProfile = preset.StyleId;
            for (int i = 0; i < copy.Materials.Count; i++)
            {
                copy.Materials[i] = ApplyStyleToMaterial(copy.Materials[i], preset.StyleId);
            }
            return copy;
        }

        private static void ApplyMaterialOverrideObject(OpenVfxMaterialSpec target, JsonValue overrideObj)
        {
            if (overrideObj.TryGetProperty("shaderContract", out var sc))
            {
                string contract = sc.AsString(null);
                if (!string.IsNullOrEmpty(contract)) target.ShaderContract = contract;
            }
            if (overrideObj.TryGetProperty("blendMode", out var bm))
            {
                string blend = bm.AsString(null);
                if (!string.IsNullOrEmpty(blend)) target.BlendMode = blend;
            }
            if (overrideObj.TryGetProperty("cullMode", out var cm))
            {
                string cull = cm.AsString(null);
                if (!string.IsNullOrEmpty(cull)) target.CullMode = cull;
            }
            if (overrideObj.TryGetProperty("colorTint", out var ct))
            {
                float[] tint = OpenVfxJsonHelpers.JsonToFloatArray(ct, 4);
                if (tint != null) target.ColorTint = tint;
            }
            if (overrideObj.TryGetProperty("emissionIntensity", out var ei) && (ei.Kind == JsonValueKind.Number || ei.Kind == JsonValueKind.Integer))
            {
                target.EmissionIntensity = ei.AsFloat(target.EmissionIntensity ?? 1.0f);
            }
            if (overrideObj.TryGetProperty("textures", out var texObj) && texObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in texObj.ObjectItems)
                {
                    string texId = kv.Value.AsString(null);
                    if (!string.IsNullOrEmpty(texId)) target.Textures[kv.Key] = texId;
                }
            }
            if (overrideObj.TryGetProperty("params", out var paramsObj) && paramsObj.Kind == JsonValueKind.Object)
            {
                foreach (var kv in paramsObj.ObjectItems)
                {
                    target.Params[kv.Key] = kv.Value.DeepClone();
                }
            }

            // Also support flat param keys directly inside styleOverrides.<style>
            foreach (var kv in overrideObj.ObjectItems)
            {
                if (kv.Key == "shaderContract" || kv.Key == "blendMode" || kv.Key == "cullMode" ||
                    kv.Key == "colorTint" || kv.Key == "emissionIntensity" || kv.Key == "textures" || kv.Key == "params")
                {
                    continue;
                }
                target.Params[kv.Key] = kv.Value.DeepClone();
            }
        }
    }
}
