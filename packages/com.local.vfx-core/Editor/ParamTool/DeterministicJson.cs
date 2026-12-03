using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Local.VfxCore.Editor.ParamTool
{
    public enum JsonValueKind
    {
        Null,
        Bool,
        Integer,
        Number,
        String,
        Array,
        Object
    }

    /// <summary>
    /// Zero-dependency deterministic JSON DOM.
    /// Objects always maintain keys in Ordinal sorted order for byte-identical round-trip diffs.
    /// </summary>
    public sealed class JsonValue
    {
        public JsonValueKind Kind { get; }
        public bool BoolValue { get; }
        public long LongValue { get; }
        public double DoubleValue { get; }
        public bool IsSinglePrecision { get; }
        public float FloatValue { get; }
        public string StringValue { get; }
        public List<JsonValue> ArrayItems { get; }
        public SortedDictionary<string, JsonValue> ObjectItems { get; }

        private JsonValue(JsonValueKind kind)
        {
            Kind = kind;
            if (kind == JsonValueKind.Array)
            {
                ArrayItems = new List<JsonValue>();
            }
            else if (kind == JsonValueKind.Object)
            {
                ObjectItems = new SortedDictionary<string, JsonValue>(StringComparer.Ordinal);
            }
        }

        private JsonValue(bool value)
        {
            Kind = JsonValueKind.Bool;
            BoolValue = value;
        }

        private JsonValue(long value)
        {
            Kind = JsonValueKind.Integer;
            LongValue = value;
            DoubleValue = value;
            FloatValue = value;
        }

        private JsonValue(float value)
        {
            Kind = JsonValueKind.Number;
            float clean = (float.IsNaN(value) || float.IsInfinity(value) || value == 0f) ? 0f : value;
            FloatValue = clean;
            DoubleValue = clean;
            IsSinglePrecision = true;
        }

        private JsonValue(double value)
        {
            Kind = JsonValueKind.Number;
            double clean = (double.IsNaN(value) || double.IsInfinity(value) || value == 0d) ? 0d : value;
            DoubleValue = clean;
            FloatValue = (float)clean;
            IsSinglePrecision = false;
        }

        private JsonValue(string value)
        {
            Kind = value == null ? JsonValueKind.Null : JsonValueKind.String;
            StringValue = value;
        }

        public static readonly JsonValue Null = new JsonValue(JsonValueKind.Null);

        public static JsonValue FromBool(bool v) => new JsonValue(v);
        public static JsonValue FromInt(int v) => new JsonValue((long)v);
        public static JsonValue FromLong(long v) => new JsonValue(v);
        public static JsonValue FromFloat(float v) => new JsonValue(v);
        public static JsonValue FromDouble(double v) => new JsonValue(v);
        public static JsonValue FromString(string v) => v == null ? Null : new JsonValue(v);
        public static JsonValue CreateArray() => new JsonValue(JsonValueKind.Array);
        public static JsonValue CreateObject() => new JsonValue(JsonValueKind.Object);

        public JsonValue this[string key]
        {
            get
            {
                if (Kind != JsonValueKind.Object)
                    throw new InvalidOperationException($"JsonValue is {Kind}, not Object.");
                return ObjectItems.TryGetValue(key, out JsonValue val) ? val : null;
            }
            set
            {
                if (Kind != JsonValueKind.Object)
                    throw new InvalidOperationException($"JsonValue is {Kind}, not Object.");
                ObjectItems[key] = value ?? Null;
            }
        }

        public JsonValue this[int index]
        {
            get
            {
                if (Kind != JsonValueKind.Array)
                    throw new InvalidOperationException($"JsonValue is {Kind}, not Array.");
                return ArrayItems[index];
            }
        }

        public void Add(JsonValue item)
        {
            if (Kind != JsonValueKind.Array)
                throw new InvalidOperationException($"JsonValue is {Kind}, not Array.");
            ArrayItems.Add(item ?? Null);
        }

        public bool TryGetProperty(string key, out JsonValue value)
        {
            if (Kind == JsonValueKind.Object && ObjectItems.TryGetValue(key, out value))
            {
                return true;
            }

            value = null;
            return false;
        }

        public bool AsBool(bool fallback = false) => Kind == JsonValueKind.Bool ? BoolValue : fallback;

        public int AsInt(int fallback = 0)
        {
            if (Kind == JsonValueKind.Integer) return (int)LongValue;
            if (Kind == JsonValueKind.Number) return (int)Math.Round(DoubleValue);
            return fallback;
        }

        public long AsLong(long fallback = 0L)
        {
            if (Kind == JsonValueKind.Integer) return LongValue;
            if (Kind == JsonValueKind.Number) return (long)Math.Round(DoubleValue);
            return fallback;
        }

        public float AsFloat(float fallback = 0f)
        {
            if (Kind == JsonValueKind.Number) return IsSinglePrecision ? FloatValue : (float)DoubleValue;
            if (Kind == JsonValueKind.Integer) return LongValue;
            return fallback;
        }

        public double AsDouble(double fallback = 0d)
        {
            if (Kind == JsonValueKind.Number) return DoubleValue;
            if (Kind == JsonValueKind.Integer) return LongValue;
            return fallback;
        }

        public string AsString(string fallback = null) => Kind == JsonValueKind.String ? StringValue : fallback;

        public JsonValue DeepClone()
        {
            switch (Kind)
            {
                case JsonValueKind.Null:
                    return Null;
                case JsonValueKind.Bool:
                    return FromBool(BoolValue);
                case JsonValueKind.Integer:
                    return FromLong(LongValue);
                case JsonValueKind.Number:
                    return IsSinglePrecision ? FromFloat(FloatValue) : FromDouble(DoubleValue);
                case JsonValueKind.String:
                    return FromString(StringValue);
                case JsonValueKind.Array:
                    var arr = CreateArray();
                    for (int i = 0; i < ArrayItems.Count; i++)
                    {
                        arr.Add(ArrayItems[i].DeepClone());
                    }
                    return arr;
                case JsonValueKind.Object:
                    var obj = CreateObject();
                    foreach (var kv in ObjectItems)
                    {
                        obj[kv.Key] = kv.Value.DeepClone();
                    }
                    return obj;
                default:
                    return Null;
            }
        }
    }

    /// <summary>
    /// Deterministic RFC 8259 JSON serializer and parser with sorted keys, LF newlines,
    /// and shortest lossless float formatting.
    /// </summary>
    public static class DeterministicJson
    {
        public static string Serialize(JsonValue value, bool indented = true)
        {
            var sb = new StringBuilder(1024);
            WriteValue(sb, value ?? JsonValue.Null, indented, 0);
            if (indented)
            {
                sb.Append('\n');
            }

            return sb.ToString();
        }

        public static JsonValue Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var parser = new Parser(json);
            JsonValue val = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.IsEnd)
            {
                throw parser.Error("Unexpected trailing characters after root JSON value.");
            }

            return val;
        }

        public static string FormatShortFloat(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value == 0f)
            {
                return "0";
            }

            string g7 = value.ToString("G7", CultureInfo.InvariantCulture);
            if (float.TryParse(g7, NumberStyles.Float, CultureInfo.InvariantCulture, out float check) &&
                check == value)
            {
                return NormalizeExponent(g7);
            }

            string g9 = value.ToString("G9", CultureInfo.InvariantCulture);
            return NormalizeExponent(g9);
        }

        public static string FormatShortDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value == 0d)
            {
                return "0";
            }

            // If value came from a parsed float-precision token or matches float cleanly, keep clean double roundtrip
            string g15 = value.ToString("G15", CultureInfo.InvariantCulture);
            if (double.TryParse(g15, NumberStyles.Float, CultureInfo.InvariantCulture, out double check) &&
                check == value)
            {
                return NormalizeExponent(g15);
            }

            string g17 = value.ToString("G17", CultureInfo.InvariantCulture);
            return NormalizeExponent(g17);
        }

        private static string NormalizeExponent(string text)
        {
            // Canonicalize "-0" to "0" and "1E+05" / "1E-05" to compact "1e5" / "1e-5"
            if (text == "-0") return "0";
            int eIdx = text.IndexOf('E');
            if (eIdx < 0) return text;

            string mantissa = text.Substring(0, eIdx);
            string expPart = text.Substring(eIdx + 1);
            if (int.TryParse(expPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int expVal))
            {
                return mantissa + "e" + expVal.ToString(CultureInfo.InvariantCulture);
            }

            return text;
        }

        private static void WriteValue(StringBuilder sb, JsonValue value, bool indented, int depth)
        {
            switch (value.Kind)
            {
                case JsonValueKind.Null:
                    sb.Append("null");
                    break;
                case JsonValueKind.Bool:
                    sb.Append(value.BoolValue ? "true" : "false");
                    break;
                case JsonValueKind.Integer:
                    sb.Append(value.LongValue.ToString(CultureInfo.InvariantCulture));
                    break;
                case JsonValueKind.Number:
                    sb.Append(value.IsSinglePrecision
                        ? FormatShortFloat(value.FloatValue)
                        : FormatShortDouble(value.DoubleValue));
                    break;
                case JsonValueKind.String:
                    WriteEscapedString(sb, value.StringValue);
                    break;
                case JsonValueKind.Array:
                    WriteArray(sb, value.ArrayItems, indented, depth);
                    break;
                case JsonValueKind.Object:
                    WriteObject(sb, value.ObjectItems, indented, depth);
                    break;
            }
        }

        private static void WriteArray(StringBuilder sb, List<JsonValue> items, bool indented, int depth)
        {
            if (items.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            bool inlinePrimitives = indented && items.Count <= 8 && AllSimplePrimitives(items);
            sb.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (inlinePrimitives)
                {
                    if (i > 0) sb.Append(' ');
                }
                else if (indented)
                {
                    sb.Append('\n');
                    AppendIndent(sb, depth + 1);
                }

                WriteValue(sb, items[i], indented, depth + 1);
            }

            if (indented && !inlinePrimitives)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }

            sb.Append(']');
        }

        private static bool AllSimplePrimitives(List<JsonValue> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var k = items[i].Kind;
                if (k == JsonValueKind.Array || k == JsonValueKind.Object)
                {
                    return false;
                }

                if (k == JsonValueKind.String && items[i].StringValue.Length > 24)
                {
                    return false;
                }
            }

            return true;
        }

        private static void WriteObject(StringBuilder sb, SortedDictionary<string, JsonValue> dict, bool indented, int depth)
        {
            if (dict.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            bool first = true;
            foreach (var kv in dict)
            {
                if (!first) sb.Append(',');
                first = false;

                if (indented)
                {
                    sb.Append('\n');
                    AppendIndent(sb, depth + 1);
                }

                WriteEscapedString(sb, kv.Key);
                sb.Append(indented ? ": " : ":");
                WriteValue(sb, kv.Value, indented, depth + 1);
            }

            if (indented)
            {
                sb.Append('\n');
                AppendIndent(sb, depth);
            }

            sb.Append('}');
        }

        private static void AppendIndent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++)
            {
                sb.Append("  ");
            }
        }

        private static void WriteEscapedString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _src;
            private int _pos;

            public bool IsEnd => _pos >= _src.Length;

            public Parser(string src)
            {
                _src = src;
                _pos = 0;
                // Skip UTF-8 BOM if present
                if (_src.Length > 0 && _src[0] == '\uFEFF')
                {
                    _pos = 1;
                }
            }

            public JsonValue ParseValue()
            {
                SkipWhitespace();
                if (IsEnd) throw Error("Unexpected end of JSON input.");

                char c = _src[_pos];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return JsonValue.FromString(ParseString());
                    case 't': return ParseLiteral("true", JsonValue.FromBool(true));
                    case 'f': return ParseLiteral("false", JsonValue.FromBool(false));
                    case 'n': return ParseLiteral("null", JsonValue.Null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        throw Error($"Unexpected character '{c}'.");
                }
            }

            private JsonValue ParseObject()
            {
                _pos++; // '{'
                var obj = JsonValue.CreateObject();
                SkipWhitespace();
                if (!IsEnd && _src[_pos] == '}')
                {
                    _pos++;
                    return obj;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (IsEnd || _src[_pos] != '"')
                    {
                        throw Error("Expected property name string in object.");
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    if (IsEnd || _src[_pos] != ':')
                    {
                        throw Error("Expected ':' after property name.");
                    }

                    _pos++;
                    JsonValue val = ParseValue();
                    obj[key] = val;

                    SkipWhitespace();
                    if (IsEnd) throw Error("Unterminated JSON object.");

                    if (_src[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_src[_pos] == '}')
                    {
                        _pos++;
                        return obj;
                    }

                    throw Error($"Expected ',' or '}}' in object, got '{_src[_pos]}'.");
                }
            }

            private JsonValue ParseArray()
            {
                _pos++; // '['
                var arr = JsonValue.CreateArray();
                SkipWhitespace();
                if (!IsEnd && _src[_pos] == ']')
                {
                    _pos++;
                    return arr;
                }

                while (true)
                {
                    arr.Add(ParseValue());
                    SkipWhitespace();
                    if (IsEnd) throw Error("Unterminated JSON array.");

                    if (_src[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }

                    if (_src[_pos] == ']')
                    {
                        _pos++;
                        return arr;
                    }

                    throw Error($"Expected ',' or ']' in array, got '{_src[_pos]}'.");
                }
            }

            private string ParseString()
            {
                _pos++; // opening '"'
                var sb = new StringBuilder();
                while (!IsEnd)
                {
                    char c = _src[_pos++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (IsEnd) throw Error("Unterminated escape sequence in string.");
                        char esc = _src[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 > _src.Length) throw Error("Incomplete \\uXXXX escape.");
                                string hex = _src.Substring(_pos, 4);
                                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codeUnit))
                                {
                                    throw Error($"Invalid \\u escape '\\u{hex}'.");
                                }
                                _pos += 4;
                                sb.Append((char)codeUnit);
                                break;
                            default:
                                throw Error($"Invalid escape character '\\{esc}'.");
                        }
                    }
                    else if (c < 0x20)
                    {
                        throw Error("Unescaped control character in string.");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                throw Error("Unterminated string literal.");
            }

            private JsonValue ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;

                if (_src[_pos] == '-') _pos++;
                if (IsEnd) throw Error("Incomplete number.");

                if (_src[_pos] == '0')
                {
                    _pos++;
                }
                else if (_src[_pos] >= '1' && _src[_pos] <= '9')
                {
                    while (!IsEnd && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                }
                else
                {
                    throw Error($"Invalid number start '{_src[_pos]}'.");
                }

                if (!IsEnd && _src[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    if (IsEnd || _src[_pos] < '0' || _src[_pos] > '9')
                    {
                        throw Error("Expected digit after decimal point.");
                    }
                    while (!IsEnd && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                }

                if (!IsEnd && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (!IsEnd && (_src[_pos] == '+' || _src[_pos] == '-')) _pos++;
                    if (IsEnd || _src[_pos] < '0' || _src[_pos] > '9')
                    {
                        throw Error("Expected digit in exponent.");
                    }
                    while (!IsEnd && _src[_pos] >= '0' && _src[_pos] <= '9') _pos++;
                }

                string token = _src.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lVal))
                {
                    return JsonValue.FromLong(lVal);
                }

                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal))
                {
                    return JsonValue.FromDouble(dVal);
                }

                throw Error($"Failed to parse number '{token}'.");
            }

            private JsonValue ParseLiteral(string expected, JsonValue result)
            {
                if (_pos + expected.Length > _src.Length ||
                    string.CompareOrdinal(_src, _pos, expected, 0, expected.Length) != 0)
                {
                    throw Error($"Expected literal '{expected}'.");
                }

                _pos += expected.Length;
                return result;
            }

            public void SkipWhitespace()
            {
                while (!IsEnd)
                {
                    char c = _src[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public FormatException Error(string message)
            {
                int line = 1;
                int col = 1;
                int limit = Math.Min(_pos, _src.Length);
                for (int i = 0; i < limit; i++)
                {
                    if (_src[i] == '\n')
                    {
                        line++;
                        col = 1;
                    }
                    else
                    {
                        col++;
                    }
                }

                return new FormatException($"JSON parse error at line {line}, col {col}: {message}");
            }
        }
    }
}
