using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer5;
using VFXForge.Core.Layer6;
using VFXForge.Core.Layer7;

namespace VFXForge.Editor.Layer2
{
    /// <summary>
    /// Zero-dependency recursive-descent JSON parser and pretty-printer for VFX-Forge Editor tooling.
    /// Avoids external DLL dependencies while supporting dynamic parameter maps, flexible arrays, and nested schemas.
    /// </summary>
    internal static class VfxMiniJson
    {
        public static object Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("JSON input is empty.");
            }
            var parser = new Parser(json);
            object val = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.IsEnd)
            {
                throw new FormatException($"Unexpected trailing characters at position {parser.Position}.");
            }
            return val;
        }

        public static string Serialize(object obj, bool pretty = true)
        {
            var sb = new StringBuilder(4096);
            WriteValue(sb, obj, pretty, 0);
            if (pretty) sb.Append('\n');
            return sb.ToString();
        }

        private static void WriteIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++) sb.Append("  ");
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            if (value is string s)
            {
                WriteString(sb, s);
                return;
            }
            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }
            if (value is int i32)
            {
                sb.Append(i32.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is long i64)
            {
                sb.Append(i64.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (value is float f)
            {
                if (float.IsNaN(f) || float.IsInfinity(f)) f = 0f;
                sb.Append(Math.Round(f, 4).ToString("0.####", CultureInfo.InvariantCulture));
                return;
            }
            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) d = 0d;
                sb.Append(Math.Round(d, 4).ToString("0.####", CultureInfo.InvariantCulture));
                return;
            }
            if (value is IDictionary dict)
            {
                if (dict.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }
                sb.Append('{');
                if (pretty) sb.Append('\n');
                bool first = true;
                foreach (DictionaryEntry kv in dict)
                {
                    if (!first)
                    {
                        sb.Append(',');
                        if (pretty) sb.Append('\n');
                    }
                    first = false;
                    if (pretty) WriteIndent(sb, indent + 1);
                    WriteString(sb, Convert.ToString(kv.Key, CultureInfo.InvariantCulture));
                    sb.Append(pretty ? ": " : ":");
                    WriteValue(sb, kv.Value, pretty, indent + 1);
                }
                if (pretty)
                {
                    sb.Append('\n');
                    WriteIndent(sb, indent);
                }
                sb.Append('}');
                return;
            }
            if (value is IList list)
            {
                if (list.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }
                bool compactPrimitiveArray = true;
                if (list.Count > 6)
                {
                    compactPrimitiveArray = false;
                }
                else
                {
                    for (int idx = 0; idx < list.Count; idx++)
                    {
                        if (list[idx] is IDictionary || list[idx] is IList)
                        {
                            compactPrimitiveArray = false;
                            break;
                        }
                    }
                }

                sb.Append('[');
                if (pretty && !compactPrimitiveArray) sb.Append('\n');
                for (int idx = 0; idx < list.Count; idx++)
                {
                    if (idx > 0)
                    {
                        sb.Append(',');
                        if (pretty) sb.Append(compactPrimitiveArray ? ' ' : '\n');
                    }
                    if (pretty && !compactPrimitiveArray) WriteIndent(sb, indent + 1);
                    WriteValue(sb, list[idx], pretty, indent + 1);
                }
                if (pretty && !compactPrimitiveArray)
                {
                    sb.Append('\n');
                    WriteIndent(sb, indent);
                }
                sb.Append(']');
                return;
            }

            WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(str))
            {
                for (int i = 0; i < str.Length; i++)
                {
                    char c = str[i];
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
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _src;
            public int Position { get; private set; }
            public bool IsEnd => Position >= _src.Length;

            public Parser(string src)
            {
                _src = src;
                Position = 0;
            }

            public void SkipWhitespace()
            {
                while (Position < _src.Length && char.IsWhiteSpace(_src[Position]))
                {
                    Position++;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (IsEnd) throw new FormatException("Unexpected end of JSON.");

                char c = _src[Position];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': return ParseLiteral("true", true);
                    case 'f': return ParseLiteral("false", false);
                    case 'n': return ParseLiteral("null", null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        throw new FormatException($"Unexpected token '{c}' at position {Position}.");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                Position++; // skip '{'
                SkipWhitespace();
                if (!IsEnd && _src[Position] == '}')
                {
                    Position++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (IsEnd || _src[Position] != '"')
                    {
                        throw new FormatException($"Expected string key at position {Position}.");
                    }
                    string key = ParseString();
                    SkipWhitespace();
                    if (IsEnd || _src[Position] != ':')
                    {
                        throw new FormatException($"Expected ':' after key '{key}' at position {Position}.");
                    }
                    Position++;
                    object val = ParseValue();
                    dict[key] = val;
                    SkipWhitespace();
                    if (IsEnd) throw new FormatException("Unterminated JSON object.");
                    if (_src[Position] == '}')
                    {
                        Position++;
                        return dict;
                    }
                    if (_src[Position] != ',')
                    {
                        throw new FormatException($"Expected ',' or '}}' at position {Position}.");
                    }
                    Position++;
                }
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                Position++; // skip '['
                SkipWhitespace();
                if (!IsEnd && _src[Position] == ']')
                {
                    Position++;
                    return list;
                }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (IsEnd) throw new FormatException("Unterminated JSON array.");
                    if (_src[Position] == ']')
                    {
                        Position++;
                        return list;
                    }
                    if (_src[Position] != ',')
                    {
                        throw new FormatException($"Expected ',' or ']' at position {Position}.");
                    }
                    Position++;
                }
            }

            private string ParseString()
            {
                Position++; // skip '"'
                var sb = new StringBuilder();
                while (!IsEnd)
                {
                    char c = _src[Position++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        if (IsEnd) throw new FormatException("Unterminated escape sequence.");
                        char esc = _src[Position++];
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
                                if (Position + 4 > _src.Length) throw new FormatException("Invalid unicode escape.");
                                string hex = _src.Substring(Position, 4);
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                Position += 4;
                                break;
                            default:
                                throw new FormatException($"Invalid escape character '\\{esc}' at position {Position - 1}.");
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("Unterminated string literal.");
            }

            private object ParseLiteral(string literal, object value)
            {
                if (Position + literal.Length > _src.Length ||
                    !string.Equals(_src.Substring(Position, literal.Length), literal, StringComparison.Ordinal))
                {
                    throw new FormatException($"Expected '{literal}' at position {Position}.");
                }
                Position += literal.Length;
                return value;
            }

            private object ParseNumber()
            {
                int start = Position;
                if (_src[Position] == '-') Position++;
                bool isFloat = false;
                while (!IsEnd && char.IsDigit(_src[Position])) Position++;
                if (!IsEnd && _src[Position] == '.')
                {
                    isFloat = true;
                    Position++;
                    while (!IsEnd && char.IsDigit(_src[Position])) Position++;
                }
                if (!IsEnd && (_src[Position] == 'e' || _src[Position] == 'E'))
                {
                    isFloat = true;
                    Position++;
                    if (!IsEnd && (_src[Position] == '+' || _src[Position] == '-')) Position++;
                    while (!IsEnd && char.IsDigit(_src[Position])) Position++;
                }

                string raw = _src.Substring(start, Position - start);
                if (!isFloat && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lVal))
                {
                    return lVal;
                }
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal))
                {
                    return dVal;
                }
                throw new FormatException($"Invalid number '{raw}' at position {start}.");
            }
        }
    }

    [Serializable]
    public class VfxCompileIssue
    {
        public string code;
        public string severity; // "Error" | "Warning" | "Info"
        public string field;
        public string message;
    }

    [Serializable]
    public class VfxCompileResult
    {
        public bool passed;
        public string recipeId;
        public string displayName;
        public string archetype;
        public string lifecycleMode;
        public string styleFamily;
        public string sourceJsonPath;
        public string recipeAssetPath;
        public string styleAssetPath;
        public string prefabAssetPath;
        public bool layer4Passed;
        public bool verifyExecuted;
        public bool layer7Passed;
        public bool captureExecuted;
        public string framesDirectory;
        public int frameCount;
        public int fps;
        public float durationSeconds;
        public int peakTriangles;
        public int triangleLimit;
        public int peakActiveParticles;
        public int peakEstimatedBatches;
        public int batchLimit;
        public float peakTextureVramMB;
        public float vramLimitMB;
        public int pinkMaterialCount;
        public int consoleErrorCount;
        public List<string> missingPoolAssets = new List<string>();
        public List<VfxCompileIssue> issues = new List<VfxCompileIssue>();
        public List<BudgetCheckItem> budgetChecks = new List<BudgetCheckItem>();
    }

    /// <summary>
    /// Bidirectional JSON &lt;-&gt; Unity Compiler (Milestone M2 / v2.0.1).
    /// - CompileRecipeFromJson: validates schema, 64 params, and Layer 4 CompositionRuleValidator; generates persistent
    ///   RecipeAsset, BoundedStyleProfile, baked Material assets, and out-of-the-box Prefab using multi-root UPM/Assets
    ///   pool asset resolution; optionally executes Layer 7 PerformanceBudgetGate verification and 20fps capture.
    /// - ExportRecipeToJson: losslessly serializes any VfxRecipeAsset + BoundedStyleProfile back to Draft 2020-12 JSON.
    /// </summary>
    public static class VfxRecipeJsonCompiler
    {
        private const string DefaultPackageRoot = "Packages/com.vfxforge.core";
        private const string LegacyAssetsPoolRoot = "Assets/VFXForge/PoolAssets";
        private const string GeneratedRoot = "Assets/VFXForge/Generated";
        private static int _consoleErrorCounter;
        [ThreadStatic] private static List<string> _activeMissingPoolAssets;

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _consoleErrorCounter++;
            }
        }

        // =========================================================================
        // BATCHMODE ENTRY POINT (CALLED BY Tools/vfx_forge_cli.py build)
        // =========================================================================

        public static void BuildRecipeBatch()
        {
            string jsonPath = GetArgValue("-vfxRecipeJson");
            string outputDir = GetArgValue("-vfxOutputDir");
            bool runVerify = HasFlag("-vfxVerify");
            bool runCapture = HasFlag("-vfxCapture");

            if (string.IsNullOrWhiteSpace(jsonPath))
            {
                Debug.LogError("[VfxRecipeJsonCompiler] Missing required -vfxRecipeJson argument.");
                EditorApplication.Exit(1);
                return;
            }

            var result = CompileRecipeFromJson(jsonPath, runVerify, runCapture, outputDir);

            string reportDir = !string.IsNullOrWhiteSpace(outputDir)
                ? outputDir
                : Path.Combine(GetForgeRoot(), "Reports", "m2_cli_builds", string.IsNullOrEmpty(result.recipeId) ? "unknown" : result.recipeId);
            Directory.CreateDirectory(reportDir);
            string reportPath = Path.Combine(reportDir, "build_report.json");
            File.WriteAllText(reportPath, SerializeCompileResult(result), new UTF8Encoding(false));

            if (!result.passed)
            {
                Debug.LogError($"[VfxRecipeJsonCompiler] Build FAILED for '{jsonPath}'. Report: {reportPath}");
                foreach (var issue in result.issues)
                {
                    if (issue.severity == "Error")
                    {
                        Debug.LogError($"  [{issue.code}] ({issue.field}): {issue.message}");
                    }
                }
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"[VfxRecipeJsonCompiler] Build PASSED for '{result.recipeId}'. Prefab: {result.prefabAssetPath} | Report: {reportPath}");
        }

        // =========================================================================
        // JSON -> UNITY COMPILER
        // =========================================================================

        public static VfxCompileResult CompileRecipeFromJson(
            string jsonPath,
            bool runVerify = false,
            bool runCapture = false,
            string captureOutputDir = null,
            bool persistAssets = true,
            string outputRootAssetPath = null,
            bool failOnMissingPoolAssets = false)
        {
            var result = new VfxCompileResult
            {
                sourceJsonPath = jsonPath ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(jsonPath) || !File.Exists(jsonPath))
            {
                AddError(result, "M2_FILE_NOT_FOUND", "sourceJsonPath", $"Recipe JSON file does not exist: '{jsonPath}'.");
                return result;
            }

            string rawJson = File.ReadAllText(jsonPath, Encoding.UTF8);
            return CompileRecipeFromJsonText(
                rawJson,
                jsonPath,
                runVerify,
                runCapture,
                captureOutputDir,
                persistAssets,
                outputRootAssetPath,
                failOnMissingPoolAssets);
        }

        public static VfxCompileResult CompileRecipeFromJsonText(
            string rawJson,
            string sourceLabel = "<memory>",
            bool runVerify = false,
            bool runCapture = false,
            string captureOutputDir = null,
            bool persistAssets = true,
            string outputRootAssetPath = null,
            bool failOnMissingPoolAssets = false)
        {
            var result = new VfxCompileResult
            {
                sourceJsonPath = sourceLabel ?? "<memory>"
            };

            Dictionary<string, object> rootObj;
            try
            {
                object parsed = VfxMiniJson.Deserialize(rawJson);
                rootObj = parsed as Dictionary<string, object>;
                if (rootObj == null)
                {
                    AddError(result, "M2_JSON_ROOT", "$", "Root JSON value must be an object.");
                    return result;
                }
            }
            catch (Exception ex)
            {
                AddError(result, "M2_JSON_SYNTAX", "$", $"Invalid JSON syntax: {ex.Message}");
                return result;
            }

            // 1. Required header fields
            string schemaVersion = GetString(rootObj, "schemaVersion");
            string recipeId = GetString(rootObj, "recipeId");
            string displayName = GetString(rootObj, "displayName");
            string archetypeStr = GetString(rootObj, "archetype");
            string lifecycleStr = GetString(rootObj, "lifecycleMode");
            string styleFamilyStr = GetString(rootObj, "styleFamily");

            if (string.IsNullOrWhiteSpace(schemaVersion))
                AddError(result, "M2_REQUIRED_FIELD", "schemaVersion", "Missing required field 'schemaVersion'.");
            if (string.IsNullOrWhiteSpace(recipeId))
                AddError(result, "M2_REQUIRED_FIELD", "recipeId", "Missing required field 'recipeId'.");
            if (string.IsNullOrWhiteSpace(displayName))
                AddError(result, "M2_REQUIRED_FIELD", "displayName", "Missing required field 'displayName'.");

            if (!TryParseEnum(archetypeStr, out VfxArchetype archetype))
                AddError(result, "M2_INVALID_ENUM", "archetype", $"Invalid archetype '{archetypeStr}'.");
            if (!TryParseEnum(lifecycleStr, out VfxLifecycleMode lifecycleMode))
                AddError(result, "M2_INVALID_ENUM", "lifecycleMode", $"Invalid lifecycleMode '{lifecycleStr}'.");
            if (!TryParseEnum(styleFamilyStr, out VfxStyleFamily styleFamily))
                AddError(result, "M2_INVALID_ENUM", "styleFamily", $"Invalid styleFamily '{styleFamilyStr}'.");

            result.recipeId = recipeId ?? string.Empty;
            result.displayName = displayName ?? string.Empty;
            result.archetype = archetype.ToString();
            result.lifecycleMode = lifecycleMode.ToString();
            result.styleFamily = styleFamily.ToString();

            // 2. Parse optional budgetLimits and enforce no-relaxation redline
            int globalTriLimit = (archetype == VfxArchetype.Burst_Impact || archetype == VfxArchetype.Continuous_Fluid_Env)
                ? PerformanceBudgetGate.MaxTrianglesBurst
                : PerformanceBudgetGate.MaxTrianglesCompact;
            int customTriLimit = globalTriLimit;
            int customParticleLimit = PerformanceBudgetGate.MaxActiveParticles;
            int customBatchLimit = PerformanceBudgetGate.MaxBatches;
            float customVramLimit = PerformanceBudgetGate.MaxTextureVramMB;

            if (rootObj.TryGetValue("budgetLimits", out object budgetObj) && budgetObj != null)
            {
                if (budgetObj is Dictionary<string, object> bDict)
                {
                    if (TryGetNumber(bDict, "maxTriangles", out float mt))
                    {
                        int mti = Mathf.RoundToInt(mt);
                        if (mti <= 0 || mti > globalTriLimit)
                            AddError(result, "M2_BUDGET_REDLINE", "budgetLimits.maxTriangles", $"maxTriangles={mti} exceeds global Layer 7 redline <= {globalTriLimit}.");
                        else
                            customTriLimit = mti;
                    }
                    if (TryGetNumber(bDict, "maxActiveParticles", out float mp))
                    {
                        int mpi = Mathf.RoundToInt(mp);
                        if (mpi < 0 || mpi > PerformanceBudgetGate.MaxActiveParticles)
                            AddError(result, "M2_BUDGET_REDLINE", "budgetLimits.maxActiveParticles", $"maxActiveParticles={mpi} exceeds global Layer 7 redline <= {PerformanceBudgetGate.MaxActiveParticles}.");
                        else
                            customParticleLimit = mpi;
                    }
                    if (TryGetNumber(bDict, "maxBatches", out float mb))
                    {
                        int mbi = Mathf.RoundToInt(mb);
                        if (mbi <= 0 || mbi > PerformanceBudgetGate.MaxBatches)
                            AddError(result, "M2_BUDGET_REDLINE", "budgetLimits.maxBatches", $"maxBatches={mbi} exceeds global Layer 7 redline <= {PerformanceBudgetGate.MaxBatches}.");
                        else
                            customBatchLimit = mbi;
                    }
                    if (TryGetNumber(bDict, "maxTextureVramMB", out float mv))
                    {
                        if (mv <= 0f || mv > PerformanceBudgetGate.MaxTextureVramMB)
                            AddError(result, "M2_BUDGET_REDLINE", "budgetLimits.maxTextureVramMB", $"maxTextureVramMB={mv:F2} exceeds global Layer 7 redline <= {PerformanceBudgetGate.MaxTextureVramMB:F1} MB.");
                        else
                            customVramLimit = mv;
                    }
                }
                else
                {
                    AddError(result, "M2_TYPE_ERROR", "budgetLimits", "budgetLimits must be an object.");
                }
            }

            // 3. Parse defaultParameters (all 39 VfxParamId supported, strict validation)
            VfxParameterBlock defaultParams = VfxParameterBlock.CreateDefault();
            if (rootObj.TryGetValue("defaultParameters", out object paramsObj) && paramsObj != null)
            {
                if (paramsObj is Dictionary<string, object> pDict)
                {
                    ParseParameterBlock(pDict, ref defaultParams, result);
                }
                else
                {
                    AddError(result, "M2_TYPE_ERROR", "defaultParameters", "defaultParameters must be an object.");
                }
            }

            // 4. Parse exposedParameters whitelist
            var exposedList = new List<string>();
            if (rootObj.TryGetValue("exposedParameters", out object expObj) && expObj != null)
            {
                if (expObj is List<object> eList)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < eList.Count; i++)
                    {
                        string pid = eList[i] as string;
                        if (string.IsNullOrWhiteSpace(pid) || !VfxParameterSchemaRegistry.TryGetDescriptor(pid, out var desc))
                        {
                            AddError(result, "M2_UNKNOWN_PARAM", $"exposedParameters[{i}]", $"Unknown exposed parameter ID '{pid}'.");
                        }
                        else if (seen.Add(desc.id))
                        {
                            exposedList.Add(desc.id);
                        }
                    }
                }
                else
                {
                    AddError(result, "M2_TYPE_ERROR", "exposedParameters", "exposedParameters must be an array of parameter IDs.");
                }
            }

            // 5. Build temporary in-memory BoundedStyleProfile & VfxRecipeAsset for Layer 4 Validation
            var tempStyle = ScriptableObject.CreateInstance<BoundedStyleProfile>();
            var tempRecipe = ScriptableObject.CreateInstance<VfxRecipeAsset>();

            try
            {
                PopulateStyleProfile(rootObj, tempStyle, recipeId, displayName, styleFamily, ref defaultParams, result);
                PopulateRecipeAsset(rootObj, tempRecipe, tempStyle, recipeId, displayName, archetype, lifecycleMode, styleFamily, defaultParams, exposedList, result);

                // 6. Execute Layer 4 CompositionRuleValidator HARD CHECK before touching disk!
                var l4Report = CompositionRuleValidator.Validate(tempRecipe);
                result.layer4Passed = l4Report.passed;
                foreach (var l4Issue in l4Report.issues)
                {
                    result.issues.Add(new VfxCompileIssue
                    {
                        code = l4Issue.ruleCode,
                        severity = l4Issue.severity.ToString(),
                        field = "layer4",
                        message = l4Issue.message
                    });
                }

                if (HasAnyError(result) || !l4Report.passed)
                {
                    result.passed = false;
                    return result;
                }

                // 7. Persist Assets & Build Out-of-the-Box Prefab
                if (!persistAssets)
                {
                    result.passed = true;
                    return result;
                }

                string effectiveOutputRoot = string.IsNullOrWhiteSpace(outputRootAssetPath)
                    ? GeneratedRoot
                    : outputRootAssetPath.Replace('\\', '/').TrimEnd('/');

                if (!effectiveOutputRoot.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(effectiveOutputRoot, "Assets", StringComparison.OrdinalIgnoreCase))
                {
                    AddError(
                        result,
                        "M2_READONLY_OUTPUT_ROOT",
                        "outputRootAssetPath",
                        $"Materialized output root '{effectiveOutputRoot}' must reside under writable 'Assets/' (never under read-only 'Packages/').");
                    result.passed = false;
                    return result;
                }

                string genDir = $"{effectiveOutputRoot}/{recipeId}";
                string matDir = $"{genDir}/Materials";
                EnsureAssetFolder(genDir);
                EnsureAssetFolder(matDir);

                string styleAssetPath = $"{genDir}/Style_{recipeId}.asset";
                string recipeAssetPath = $"{genDir}/Recipe_{recipeId}.asset";
                string prefabAssetPath = $"{genDir}/PF_{recipeId}.prefab";

                var persistedStyle = SaveOrUpdateStyle(styleAssetPath, tempStyle);
                var persistedRecipe = SaveOrUpdateRecipe(recipeAssetPath, tempRecipe, persistedStyle);

                // Build visual Prefab with persisted Materials and baked style/defaultParameters
                var missingAssets = new List<string>();
                List<string> previousMissingTracker = _activeMissingPoolAssets;
                _activeMissingPoolAssets = missingAssets;
                GameObject tempRoot = null;
                try
                {
                    tempRoot = BuildRuntimePrefabHierarchy(persistedRecipe, persistedStyle, matDir, out var createdMaterials);
                }
                finally
                {
                    _activeMissingPoolAssets = previousMissingTracker;
                }

                if (missingAssets.Count > 0)
                {
                    result.missingPoolAssets.AddRange(missingAssets);
                    for (int mIdx = 0; mIdx < missingAssets.Count; mIdx++)
                    {
                        string missingRel = missingAssets[mIdx];
                        if (failOnMissingPoolAssets)
                        {
                            AddError(
                                result,
                                "M2_MISSING_POOL_ASSET",
                                "poolAssets",
                                $"Required PoolAsset not found: '{missingRel}'. Check UPM package PoolAssets or Assets/VFXForge/PoolAssets.");
                        }
                        else
                        {
                            result.issues.Add(new VfxCompileIssue
                            {
                                code = "M2_MISSING_POOL_ASSET",
                                severity = "Warning",
                                field = "poolAssets",
                                message = $"PoolAsset not found: '{missingRel}'."
                            });
                        }
                    }

                    if (failOnMissingPoolAssets)
                    {
                        if (tempRoot != null) UnityEngine.Object.DestroyImmediate(tempRoot);
                        result.passed = false;
                        return result;
                    }
                }

                try
                {
                    GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabAssetPath);
                    if (savedPrefab == null)
                    {
                        AddError(result, "M2_PREFAB_SAVE_FAILED", "prefab", $"Failed to save prefab at '{prefabAssetPath}'.");
                        result.passed = false;
                        return result;
                    }
                }
                finally
                {
                    if (tempRoot != null) UnityEngine.Object.DestroyImmediate(tempRoot);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                result.styleAssetPath = styleAssetPath;
                result.recipeAssetPath = recipeAssetPath;
                result.prefabAssetPath = prefabAssetPath;
                result.triangleLimit = customTriLimit;
                result.batchLimit = customBatchLimit;
                result.vramLimitMB = customVramLimit;

                // 8. Optional Layer 7 Verify & 20fps Capture directly against the SAVED Prefab
                if (runVerify || runCapture)
                {
                    string outDir = !string.IsNullOrWhiteSpace(captureOutputDir)
                        ? captureOutputDir
                        : Path.Combine(GetForgeRoot(), "Reports", "m2_cli_builds", recipeId);
                    Directory.CreateDirectory(outDir);

                    VerifyAndCaptureSavedPrefab(
                        result,
                        prefabAssetPath,
                        persistedRecipe,
                        persistedStyle,
                        customTriLimit,
                        customParticleLimit,
                        customBatchLimit,
                        customVramLimit,
                        runCapture,
                        outDir);
                }

                result.passed = !HasAnyError(result) && result.layer4Passed && (!result.verifyExecuted || result.layer7Passed);
                return result;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempStyle);
                UnityEngine.Object.DestroyImmediate(tempRecipe);
            }
        }

        // =========================================================================
        // UNITY -> JSON REVERSE EXPORTER (LOSSLESS ROUND-TRIP)
        // =========================================================================

        public static string ExportRecipeToJson(VfxRecipeAsset recipe, BoundedStyleProfile styleOverride = null, bool prettyPrint = true)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));

            var style = styleOverride != null ? styleOverride : recipe.defaultStyleProfile;
            var root = new Dictionary<string, object>
            {
                ["$schema"] = "../../Schemas/vfx_recipe.schema.json",
                ["schemaVersion"] = VfxParameterSchemaRegistry.SchemaVersion,
                ["recipeId"] = recipe.recipeId,
                ["displayName"] = recipe.displayName,
                ["archetype"] = recipe.archetype.ToString(),
                ["lifecycleMode"] = recipe.lifecycleMode.ToString(),
                ["styleFamily"] = recipe.styleFamily.ToString(),
                ["durations"] = new Dictionary<string, object>
                {
                    ["oneShot"] = recipe.totalOneShotDuration,
                    ["start"] = recipe.startPhaseDuration,
                    ["loop"] = recipe.loopPreviewDuration,
                    ["end"] = recipe.endPhaseDuration,
                    ["cast"] = recipe.castPhaseDuration,
                    ["travel"] = recipe.travelPhaseDuration,
                    ["impact"] = recipe.impactPhaseDuration
                }
            };

            if (style != null)
            {
                root["styleProfile"] = SerializeStyleProfile(style);
            }

            var modulesOut = new List<object>();
            if (recipe.modules != null)
            {
                foreach (var m in recipe.modules)
                {
                    if (m == null) continue;
                    var mDict = new Dictionary<string, object>
                    {
                        ["moduleId"] = m.moduleId,
                        ["displayName"] = m.displayName,
                        ["category"] = m.category.ToString(),
                        ["carrier"] = m.carrier.ToString(),
                        ["massRole"] = m.massRole.ToString(),
                        ["styleFamily"] = m.styleFamily.ToString(),
                        ["mountSlot"] = m.mountSlot.ToString(),
                        ["anchorPolicy"] = m.anchorPolicy.ToString(),
                        ["billboardMode"] = m.billboardMode.ToString(),
                        ["flipbookOriginUvY"] = m.flipbookOriginUvY,
                        ["normalPivotBias"] = m.normalPivotBias,
                        ["lateThermalUpdraft"] = m.lateThermalUpdraft,
                        ["normalOffset"] = m.normalOffset,
                        ["nominalRadius"] = m.nominalRadius,
                        ["delaySec"] = m.delaySeconds,
                        ["durationSec"] = m.durationSeconds,
                        ["scale"] = new List<object> { m.baseScale.x, m.baseScale.y, m.baseScale.z },
                        ["localPositionOffset"] = new List<object> { m.localPositionOffset.x, m.localPositionOffset.y, m.localPositionOffset.z },
                        ["localEulerOffset"] = new List<object> { m.localEulerOffset.x, m.localEulerOffset.y, m.localEulerOffset.z },
                        ["participatesInLoop"] = m.participatesInLoop,
                        ["triggerOnlyOnImpact"] = m.triggerOnlyOnImpact,
                        ["styleChannelSlot"] = m.styleChannelSlot,
                        ["acceptsBoundedStyleOverride"] = m.acceptsBoundedStyleOverride,
                        ["exclusiveGroupTag"] = m.exclusiveGroupTag ?? string.Empty
                    };
                    modulesOut.Add(mDict);
                }
            }
            root["modules"] = modulesOut;

            var defParamsDict = SerializeParameterBlock(recipe.defaultParameters);
            if (defParamsDict.Count > 0)
            {
                root["defaultParameters"] = defParamsDict;
            }

            var exposedOut = new List<object>();
            if (recipe.exposedParameters != null)
            {
                foreach (var p in recipe.exposedParameters)
                {
                    if (!string.IsNullOrWhiteSpace(p)) exposedOut.Add(p);
                }
            }
            if (exposedOut.Count > 0)
            {
                root["exposedParameters"] = exposedOut;
            }

            int triLimit = (recipe.archetype == VfxArchetype.Burst_Impact || recipe.archetype == VfxArchetype.Continuous_Fluid_Env)
                ? PerformanceBudgetGate.MaxTrianglesBurst
                : PerformanceBudgetGate.MaxTrianglesCompact;
            root["budgetLimits"] = new Dictionary<string, object>
            {
                ["maxTriangles"] = triLimit,
                ["maxActiveParticles"] = PerformanceBudgetGate.MaxActiveParticles,
                ["maxBatches"] = PerformanceBudgetGate.MaxBatches,
                ["maxTextureVramMB"] = PerformanceBudgetGate.MaxTextureVramMB
            };

            return VfxMiniJson.Serialize(root, prettyPrint);
        }

        private static Dictionary<string, object> SerializeStyleProfile(BoundedStyleProfile s)
        {
            float sharpness = Mathf.Clamp(0.08f * 0.35f / Mathf.Max(0.01f, s.erosionSoftness), 0.05f, 2.0f);
            var dict = new Dictionary<string, object>
            {
                ["schemaVersion"] = VfxParameterSchemaRegistry.SchemaVersion,
                ["styleId"] = s.profileId,
                ["displayName"] = s.displayName,
                ["styleFamily"] = s.styleFamily.ToString(),
                ["primaryColorHdr"] = ColorToList(s.primaryHdrColor),
                ["secondaryColorHdr"] = ColorToList(s.secondaryHdrColor),
                ["coreHotHdrColor"] = ColorToList(s.coreHotHdrColor),
                ["smokeAlbedoTint"] = ColorToList(s.smokeAlbedoTint),
                ["smokeShadowTint"] = ColorToList(s.smokeShadowTint),
                ["decalAlbedoTint"] = ColorToList(s.decalAlbedoTint),
                ["transientLightColor"] = ColorToList(s.transientLightColor),
                ["particleAccentColor"] = ColorToList(s.particleAccentColor),
                ["forceTempRampOn6Way"] = s.forceTempRampOn6Way,
                ["recolorParticles"] = s.recolorParticles,
                ["emissionGain"] = s.heatEmissionIntensity,
                ["erosionSharpness"] = sharpness,
                ["distortionStrength"] = s.distortionStrength,
                ["lightingResponse"] = s.lightingResponse,
                ["tempoScale"] = s.tempoScale
            };

            if (s.emissiveGradient != null && s.emissiveGradient.colorKeys != null && s.emissiveGradient.colorKeys.Length >= 2)
            {
                var stops = new List<object>();
                foreach (var ck in s.emissiveGradient.colorKeys)
                {
                    stops.Add(new Dictionary<string, object>
                    {
                        ["time"] = ck.time,
                        ["color"] = ColorToList(ck.color)
                    });
                }
                dict["tempRampStops"] = stops;
            }
            return dict;
        }

        private static Dictionary<string, object> SerializeParameterBlock(in VfxParameterBlock block)
        {
            var dict = new Dictionary<string, object>();
            if (!block.HasAnyOverride) return dict;

            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                if (!block.HasOverride(d.id)) continue;

                switch (d.type)
                {
                    case VfxParamType.Float:
                        if (block.TryGetFloat(d.id, out float fv)) dict[d.id] = fv;
                        break;
                    case VfxParamType.Int:
                        if (block.TryGetInt(d.id, out int iv)) dict[d.id] = iv;
                        break;
                    case VfxParamType.Bool:
                        if (block.TryGetBool(d.id, out bool bv)) dict[d.id] = bv;
                        break;
                    case VfxParamType.Color:
                    case VfxParamType.ColorHdr:
                        if (block.TryGetColor(d.id, out Color cv)) dict[d.id] = ColorToList(cv);
                        break;
                    case VfxParamType.Enum:
                        if (block.TryGetInt(d.id, out int ev))
                        {
                            if (d.id == VfxParamId.BillboardMode) dict[d.id] = ((VfxBillboardMode)ev).ToString();
                            else if (d.id == VfxParamId.SurfaceKind) dict[d.id] = ((VfxSurfaceKind)ev).ToString();
                            else if (d.id == VfxParamId.QualityPreset) dict[d.id] = ((VfxQualityPreset)ev).ToString();
                            else if (d.id == VfxParamId.LodTier) dict[d.id] = ((VfxLodTier)ev).ToString();
                            else dict[d.id] = ev;
                        }
                        break;
                }
            }

            return dict;
        }

        // =========================================================================
        // JSON PARSING HELPERS (STYLE, RECIPE, 64 PARAMETERS)
        // =========================================================================

        private static void ParseParameterBlock(Dictionary<string, object> pDict, ref VfxParameterBlock block, VfxCompileResult result)
        {
            foreach (var kv in pDict)
            {
                string key = kv.Key;
                object rawVal = kv.Value;

                if (!VfxParameterSchemaRegistry.TryGetDescriptor(key, out var desc))
                {
                    AddError(result, "M2_UNKNOWN_PARAM", $"defaultParameters.{key}", $"Parameter '{key}' is not in the 64-parameter VfxParameterSchemaRegistry.");
                    continue;
                }

                switch (desc.type)
                {
                    case VfxParamType.Float:
                        if (!TryConvertFloat(rawVal, out float fv))
                        {
                            AddError(result, "M2_PARAM_TYPE", $"defaultParameters.{key}", $"Expected numeric value for '{desc.id}'.");
                        }
                        else if (fv < desc.minValue || fv > desc.maxValue)
                        {
                            AddError(result, "M2_PARAM_RANGE", $"defaultParameters.{key}", $"Value {fv} out of range [{desc.minValue}, {desc.maxValue}] for '{desc.id}'.");
                        }
                        else
                        {
                            block.TrySetFloat(desc.id, fv);
                        }
                        break;

                    case VfxParamType.Int:
                        if (!TryConvertFloat(rawVal, out float ivf))
                        {
                            AddError(result, "M2_PARAM_TYPE", $"defaultParameters.{key}", $"Expected integer value for '{desc.id}'.");
                        }
                        else
                        {
                            int iv = Mathf.RoundToInt(ivf);
                            if (iv < desc.minValue || iv > desc.maxValue)
                                AddError(result, "M2_PARAM_RANGE", $"defaultParameters.{key}", $"Value {iv} out of range [{desc.minValue}, {desc.maxValue}] for '{desc.id}'.");
                            else
                                block.TrySetInt(desc.id, iv);
                        }
                        break;

                    case VfxParamType.Bool:
                        if (rawVal is bool bv)
                        {
                            block.TrySetBool(desc.id, bv);
                        }
                        else
                        {
                            AddError(result, "M2_PARAM_TYPE", $"defaultParameters.{key}", $"Expected boolean value for '{desc.id}'.");
                        }
                        break;

                    case VfxParamType.Color:
                    case VfxParamType.ColorHdr:
                        float maxCh = desc.type == VfxParamType.ColorHdr ? 16.0f : 1.0f;
                        if (!TryConvertColor(rawVal, maxCh, out Color col, out string colErr))
                        {
                            AddError(result, "M2_PARAM_COLOR", $"defaultParameters.{key}", colErr);
                        }
                        else
                        {
                            block.TrySetColor(desc.id, col);
                        }
                        break;

                    case VfxParamType.Enum:
                        if (rawVal is string enumStr)
                        {
                            if (TryParseParamEnum(desc.id, enumStr, out int enumInt))
                            {
                                block.TrySetInt(desc.id, enumInt);
                            }
                            else
                            {
                                AddError(result, "M2_PARAM_ENUM", $"defaultParameters.{key}", $"Invalid enum value '{enumStr}' for '{desc.id}'.");
                            }
                        }
                        else if (TryConvertFloat(rawVal, out float evf))
                        {
                            int ev = Mathf.RoundToInt(evf);
                            if (ev < desc.minValue || ev > desc.maxValue)
                                AddError(result, "M2_PARAM_RANGE", $"defaultParameters.{key}", $"Enum value {ev} out of range [{desc.minValue}, {desc.maxValue}] for '{desc.id}'.");
                            else
                                block.TrySetInt(desc.id, ev);
                        }
                        else
                        {
                            AddError(result, "M2_PARAM_TYPE", $"defaultParameters.{key}", $"Expected enum string or integer for '{desc.id}'.");
                        }
                        break;
                }
            }
        }

        private static void PopulateStyleProfile(
            Dictionary<string, object> rootObj,
            BoundedStyleProfile style,
            string recipeId,
            string displayName,
            VfxStyleFamily recipeFamily,
            ref VfxParameterBlock defaultParams,
            VfxCompileResult result)
        {
            style.profileId = $"style_{recipeId}";
            style.displayName = $"{displayName} Style";
            style.styleFamily = recipeFamily;

            // Optional reference to existing style profile as starting point.
            // In standalone downstream projects importing a self-contained UPM/unitypackage,
            // recipes embed a full inline "styleProfile" dictionary alongside "styleProfileId";
            // when the referenced asset does not yet exist in the host project, fall back cleanly
            // to materializing from the inline styleProfile instead of failing with M2_STYLE_NOT_FOUND.
            bool hasInlineStyleProfile =
                rootObj.TryGetValue("styleProfile", out object inlineSpProbe) &&
                inlineSpProbe is Dictionary<string, object>;
            string refStyleId = GetString(rootObj, "styleProfileId");
            if (!string.IsNullOrWhiteSpace(refStyleId))
            {
                var found = FindStyleProfileById(refStyleId);
                if (found != null)
                {
                    CopyStyleFields(found, style);
                }
                else if (hasInlineStyleProfile)
                {
                    style.profileId = refStyleId;
                }
                else
                {
                    AddError(result, "M2_STYLE_NOT_FOUND", "styleProfileId", $"Referenced styleProfileId '{refStyleId}' was not found in project.");
                }
            }

            if (rootObj.TryGetValue("styleProfile", out object spObj) && spObj != null)
            {
                if (spObj is Dictionary<string, object> sp)
                {
                    string sid = GetString(sp, "styleId");
                    if (!string.IsNullOrWhiteSpace(sid)) style.profileId = sid;
                    string sname = GetString(sp, "displayName");
                    if (!string.IsNullOrWhiteSpace(sname)) style.displayName = sname;

                    string sfStr = GetString(sp, "styleFamily");
                    if (!string.IsNullOrWhiteSpace(sfStr))
                    {
                        if (TryParseEnum(sfStr, out VfxStyleFamily sf))
                        {
                            style.styleFamily = sf;
                        }
                        else
                        {
                            AddError(result, "M2_INVALID_ENUM", "styleProfile.styleFamily", $"Invalid styleFamily '{sfStr}'.");
                        }
                    }

                    if (sp.TryGetValue("primaryColorHdr", out object pc) && TryConvertColor(pc, 16f, out Color pCol, out string pErr))
                        style.primaryHdrColor = pCol;
                    else if (sp.ContainsKey("primaryColorHdr"))
                        AddError(result, "M2_STYLE_COLOR", "styleProfile.primaryColorHdr", "Invalid HDR color.");

                    if (sp.TryGetValue("secondaryColorHdr", out object sc) && TryConvertColor(sc, 16f, out Color sCol, out _))
                        style.secondaryHdrColor = sCol;
                    else if (sp.ContainsKey("secondaryColorHdr"))
                        AddError(result, "M2_STYLE_COLOR", "styleProfile.secondaryColorHdr", "Invalid HDR color.");

                    if (sp.TryGetValue("coreHotHdrColor", out object cc) && TryConvertColor(cc, 16f, out Color cCol, out _))
                        style.coreHotHdrColor = cCol;
                    else if (sp.ContainsKey("primaryColorHdr"))
                        style.coreHotHdrColor = Color.Lerp(style.primaryHdrColor, new Color(2.8f, 2.8f, 3.0f, 1f), 0.55f);

                    if (sp.TryGetValue("smokeAlbedoTint", out object smc) && TryConvertColor(smc, 1f, out Color smCol, out _))
                        style.smokeAlbedoTint = smCol;
                    if (sp.TryGetValue("smokeShadowTint", out object shc) && TryConvertColor(shc, 1f, out Color shCol, out _))
                        style.smokeShadowTint = shCol;
                    if (sp.TryGetValue("decalAlbedoTint", out object dc) && TryConvertColor(dc, 1f, out Color dCol, out _))
                        style.decalAlbedoTint = dCol;
                    if (sp.TryGetValue("transientLightColor", out object lc) && TryConvertColor(lc, 1f, out Color lCol, out _))
                        style.transientLightColor = lCol;
                    else if (sp.ContainsKey("primaryColorHdr"))
                        style.transientLightColor = NormalizeToLdr(style.primaryHdrColor);

                    if (sp.TryGetValue("particleAccentColor", out object pac) && TryConvertColor(pac, 1f, out Color paCol, out _))
                        style.particleAccentColor = paCol;
                    else if (sp.ContainsKey("primaryColorHdr"))
                        style.particleAccentColor = Color.Lerp(NormalizeToLdr(style.primaryHdrColor), Color.white, 0.25f);

                    if (TryGetBool(sp, "forceTempRampOn6Way", out bool forceRamp)) style.forceTempRampOn6Way = forceRamp;
                    if (TryGetBool(sp, "recolorParticles", out bool recolor)) style.recolorParticles = recolor;
                    if (TryGetNumber(sp, "emissionGain", out float eg)) style.heatEmissionIntensity = Mathf.Clamp(eg, 0f, 12f);
                    if (TryGetNumber(sp, "erosionSharpness", out float es))
                        style.erosionSoftness = Mathf.Clamp(0.08f * (0.35f / Mathf.Max(0.05f, es)), 0.01f, 0.5f);
                    if (TryGetNumber(sp, "distortionStrength", out float ds)) style.distortionStrength = Mathf.Clamp(ds, 0f, 0.5f);
                    if (TryGetNumber(sp, "lightingResponse", out float lr)) style.lightingResponse = Mathf.Clamp(lr, 0f, 3f);
                    if (TryGetNumber(sp, "tempoScale", out float ts)) style.tempoScale = Mathf.Clamp(ts, 0.4f, 2.5f);

                    if (sp.TryGetValue("tempRampStops", out object stopsObj) && stopsObj is List<object> stopsList && stopsList.Count >= 2)
                    {
                        var colorKeys = new List<GradientColorKey>();
                        for (int i = 0; i < stopsList.Count && i < 8; i++)
                        {
                            if (stopsList[i] is Dictionary<string, object> st &&
                                TryGetNumber(st, "time", out float t) &&
                                st.TryGetValue("color", out object cObj) &&
                                TryConvertColor(cObj, 16f, out Color stopCol, out _))
                            {
                                colorKeys.Add(new GradientColorKey(stopCol, Mathf.Clamp01(t)));
                            }
                            else
                            {
                                AddError(result, "M2_STYLE_RAMP", $"styleProfile.tempRampStops[{i}]", "Invalid tempRampStop entry (expected {time, color}).");
                            }
                        }
                        if (colorKeys.Count >= 2)
                        {
                            var grad = new Gradient();
                            grad.SetKeys(colorKeys.ToArray(), new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                            style.emissiveGradient = grad;
                        }
                    }
                }
                else
                {
                    AddError(result, "M2_TYPE_ERROR", "styleProfile", "styleProfile must be an object.");
                }
            }

            // Mirror visual overrides from defaultParameters if styleProfile was not explicitly overriding them
            if (defaultParams.HasOverride(VfxParameterMask.PrimaryColorHdr) && !rootObj.ContainsKey("styleProfile"))
            {
                style.primaryHdrColor = defaultParams.primaryColorHdr;
                style.transientLightColor = NormalizeToLdr(defaultParams.primaryColorHdr);
                style.particleAccentColor = Color.Lerp(style.transientLightColor, Color.white, 0.25f);
            }
            if (defaultParams.HasOverride(VfxParameterMask.SecondaryColorHdr) && !rootObj.ContainsKey("styleProfile"))
            {
                style.secondaryHdrColor = defaultParams.secondaryColorHdr;
            }
            if (defaultParams.HasOverride(VfxParameterMask.SmokeAlbedoTint) && !rootObj.ContainsKey("styleProfile"))
            {
                style.smokeAlbedoTint = defaultParams.smokeAlbedoTint;
            }
        }

        private static void PopulateRecipeAsset(
            Dictionary<string, object> rootObj,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            string recipeId,
            string displayName,
            VfxArchetype archetype,
            VfxLifecycleMode lifecycleMode,
            VfxStyleFamily styleFamily,
            VfxParameterBlock defaultParams,
            List<string> exposedParams,
            VfxCompileResult result)
        {
            recipe.recipeId = recipeId ?? "vfx_recipe_default";
            recipe.displayName = displayName ?? "Untitled";
            recipe.archetype = archetype;
            recipe.lifecycleMode = lifecycleMode;
            recipe.styleFamily = styleFamily;
            recipe.defaultStyleProfile = style;
            recipe.defaultParameters = defaultParams;
            recipe.exposedParameters = new List<string>(exposedParams);

            // Default durations by archetype
            recipe.totalOneShotDuration = archetype == VfxArchetype.Slash_Trail ? 1.0f : 1.6f;
            recipe.startPhaseDuration = 0.50f;
            recipe.loopPreviewDuration = 1.50f;
            recipe.endPhaseDuration = 0.60f;
            recipe.castPhaseDuration = 0.35f;
            recipe.travelPhaseDuration = 0.50f;
            recipe.impactPhaseDuration = 0.75f;

            if (rootObj.TryGetValue("durations", out object durObj) && durObj is Dictionary<string, object> dDict)
            {
                if (TryGetNumber(dDict, "oneShot", out float dOne)) recipe.totalOneShotDuration = Mathf.Max(0.05f, dOne);
                if (TryGetNumber(dDict, "start", out float dSt)) recipe.startPhaseDuration = Mathf.Max(0f, dSt);
                if (TryGetNumber(dDict, "loop", out float dLp)) recipe.loopPreviewDuration = Mathf.Max(0f, dLp);
                if (TryGetNumber(dDict, "end", out float dEn)) recipe.endPhaseDuration = Mathf.Max(0.05f, dEn);
                if (TryGetNumber(dDict, "cast", out float dCa)) recipe.castPhaseDuration = Mathf.Max(0f, dCa);
                if (TryGetNumber(dDict, "travel", out float dTr)) recipe.travelPhaseDuration = Mathf.Max(0.05f, dTr);
                if (TryGetNumber(dDict, "impact", out float dIm)) recipe.impactPhaseDuration = Mathf.Max(0.1f, dIm);
            }

            recipe.modules = new List<VfxSubEffectModule>();

            // Parse explicit modules[] OR inherit from baseTemplateId
            if (rootObj.TryGetValue("modules", out object modsObj) && modsObj is List<object> modsList && modsList.Count > 0)
            {
                for (int i = 0; i < modsList.Count; i++)
                {
                    if (!(modsList[i] is Dictionary<string, object> md))
                    {
                        AddError(result, "M2_MODULE_TYPE", $"modules[{i}]", "Each module entry must be an object.");
                        continue;
                    }

                    string modId = GetString(md, "moduleId");
                    if (string.IsNullOrWhiteSpace(modId))
                        AddError(result, "M2_REQUIRED_FIELD", $"modules[{i}].moduleId", "Missing required moduleId.");

                    string carrierStr = GetString(md, "carrier");
                    if (!TryParseEnum(carrierStr, out VfxCarrierType carrier))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].carrier", $"Invalid carrier '{carrierStr}'.");

                    VfxModuleCategory category = InferDefaultCategory(carrier, modId);
                    string catStr = GetString(md, "category");
                    if (!string.IsNullOrWhiteSpace(catStr) && !TryParseEnum(catStr, out category))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].category", $"Invalid category '{catStr}'.");

                    VfxMassRole massRole = VfxMassRole.Primary;
                    string massStr = GetString(md, "massRole");
                    if (!string.IsNullOrWhiteSpace(massStr) && !TryParseEnum(massStr, out massRole))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].massRole", $"Invalid massRole '{massStr}'.");

                    VfxStyleFamily modFamily = styleFamily;
                    string modFamStr = GetString(md, "styleFamily");
                    if (!string.IsNullOrWhiteSpace(modFamStr) && !TryParseEnum(modFamStr, out modFamily))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].styleFamily", $"Invalid module styleFamily '{modFamStr}'.");

                    VfxMountSlot mountSlot = VfxMountSlot.RootOrigin;
                    string mountStr = GetString(md, "mountSlot");
                    if (!string.IsNullOrWhiteSpace(mountStr) && !TryParseEnum(mountStr, out mountSlot))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].mountSlot", $"Invalid mountSlot '{mountStr}'.");

                    VfxAnchorPolicy anchorPolicy = VfxAnchorPolicy.OriginWorldUp;
                    string anchorStr = GetString(md, "anchorPolicy");
                    if (!string.IsNullOrWhiteSpace(anchorStr) && !TryParseEnum(anchorStr, out anchorPolicy))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].anchorPolicy", $"Invalid anchorPolicy '{anchorStr}'.");

                    VfxBillboardMode bbMode = VfxBillboardMode.CameraFacingWorldUp;
                    string bbStr = GetString(md, "billboardMode");
                    if (!string.IsNullOrWhiteSpace(bbStr) && !TryParseEnum(bbStr, out bbMode))
                        AddError(result, "M2_INVALID_ENUM", $"modules[{i}].billboardMode", $"Invalid billboardMode '{bbStr}'.");

                    if (!TryGetNumber(md, "delaySec", out float delaySec))
                        AddError(result, "M2_REQUIRED_FIELD", $"modules[{i}].delaySec", "Missing required numeric field 'delaySec'.");
                    if (!TryGetNumber(md, "durationSec", out float durationSec))
                        AddError(result, "M2_REQUIRED_FIELD", $"modules[{i}].durationSec", "Missing required numeric field 'durationSec'.");

                    Vector3 scale = Vector3.one;
                    if (md.TryGetValue("scale", out object scaleObj) && scaleObj != null)
                    {
                        if (TryConvertFloat(scaleObj, out float uScale))
                            scale = new Vector3(uScale, uScale, uScale);
                        else if (!TryConvertVec3(scaleObj, out scale))
                            AddError(result, "M2_TYPE_ERROR", $"modules[{i}].scale", "scale must be a number or [x,y,z] vector.");
                    }

                    Vector3 localPos = Vector3.zero;
                    if (md.TryGetValue("localPositionOffset", out object posObj) && posObj != null)
                        TryConvertVec3(posObj, out localPos);

                    Vector3 localEuler = Vector3.zero;
                    if (md.TryGetValue("localEulerOffset", out object eulObj) && eulObj != null)
                        TryConvertVec3(eulObj, out localEuler);

                    var mod = new VfxSubEffectModule
                    {
                        moduleId = modId ?? $"mod_{i}",
                        displayName = GetString(md, "displayName") ?? modId ?? $"Module {i}",
                        category = category,
                        carrier = carrier,
                        massRole = massRole,
                        styleFamily = modFamily,
                        mountSlot = mountSlot,
                        anchorPolicy = anchorPolicy,
                        billboardMode = bbMode,
                        flipbookOriginUvY = TryGetNumber(md, "flipbookOriginUvY", out float uvY) ? Mathf.Clamp01(uvY) : 0.21f,
                        normalPivotBias = TryGetNumber(md, "normalPivotBias", out float npb) ? npb : 0.04f,
                        lateThermalUpdraft = TryGetNumber(md, "lateThermalUpdraft", out float ltu) ? ltu : 0.14f,
                        normalOffset = TryGetNumber(md, "normalOffset", out float noff) ? noff : 0.02f,
                        nominalRadius = TryGetNumber(md, "nominalRadius", out float nr) ? Mathf.Max(0.05f, nr) : 1.5f,
                        delaySeconds = Mathf.Max(0f, delaySec),
                        durationSeconds = Mathf.Max(0.05f, durationSec),
                        baseScale = scale,
                        localPositionOffset = localPos,
                        localEulerOffset = localEuler,
                        participatesInLoop = TryGetBool(md, "participatesInLoop", out bool pil) && pil,
                        triggerOnlyOnImpact = TryGetBool(md, "triggerOnlyOnImpact", out bool toi) && toi,
                        styleChannelSlot = GetString(md, "styleChannelSlot") ?? "Primary",
                        acceptsBoundedStyleOverride = !TryGetBool(md, "acceptsBoundedStyleOverride", out bool abso) || abso,
                        exclusiveGroupTag = GetString(md, "exclusiveGroupTag") ?? string.Empty
                    };
                    recipe.modules.Add(mod);
                }
            }
            else
            {
                string baseTemplateId = GetString(rootObj, "baseTemplateId");
                if (!string.IsNullOrWhiteSpace(baseTemplateId))
                {
                    var tpl = FindRecipeById(baseTemplateId);
                    if (tpl != null && tpl.modules != null && tpl.modules.Count > 0)
                    {
                        foreach (var srcMod in tpl.modules)
                        {
                            recipe.modules.Add(CloneModule(srcMod, styleFamily));
                        }
                    }
                    else
                    {
                        AddError(result, "M2_TEMPLATE_NOT_FOUND", "baseTemplateId", $"Template recipe '{baseTemplateId}' not found or has no modules.");
                    }
                }
            }
        }

        // =========================================================================
        // PREFAB BUILDER (PERSISTENT MATERIALS + BAKED STYLE + FULL 6 ARCHETYPES)
        // =========================================================================

        /// <summary>
        /// Builds an in-memory VFX hierarchy (with transient materials and zero AssetDatabase writes)
        /// for Studio Workbench live preview or transient runtime testing.
        /// </summary>
        public static GameObject BuildRuntimeHierarchyTransient(
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            out List<Material> createdMaterials)
        {
            return BuildRuntimePrefabHierarchy(recipe, style, null, out createdMaterials);
        }

        private static GameObject BuildRuntimePrefabHierarchy(
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            string matDir,
            out List<Material> createdMaterials)
        {
            createdMaterials = new List<Material>();
            bool persist = !string.IsNullOrWhiteSpace(matDir);

            // Bake & persist optional 128x1 RGBAHalf TempRamp texture if needed for 6-Way non-orange palettes
            Texture2D persistedRampTex = null;
            if (style != null && style.forceTempRampOn6Way)
            {
                var baked = style.GetOrBakeRampTexture(true);
                if (persist)
                {
                    string rampPath = $"{matDir}/TempRamp_{recipe.recipeId}.asset";
                    var existingRamp = AssetDatabase.LoadAssetAtPath<Texture2D>(rampPath);
                    if (existingRamp != null) AssetDatabase.DeleteAsset(rampPath);
                    var rampCopy = new Texture2D(baked.width, baked.height, baked.format, false, true)
                    {
                        name = $"TempRamp_{recipe.recipeId}",
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    rampCopy.SetPixels(baked.GetPixels());
                    rampCopy.Apply(false, false);
                    AssetDatabase.CreateAsset(rampCopy, rampPath);
                    persistedRampTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rampPath);
                }
                else
                {
                    persistedRampTex = baked;
                }
            }

            switch (recipe.archetype)
            {
                case VfxArchetype.Slash_Trail:
                    return BuildSlashPrefab(recipe, style, matDir, createdMaterials);
                case VfxArchetype.Zone_Shield_Aura:
                    return BuildZonePrefab(recipe, style, matDir, createdMaterials);
                case VfxArchetype.Projectile_Beam:
                    return BuildProjectilePrefab(recipe, style, matDir, persistedRampTex, createdMaterials);
                case VfxArchetype.Continuous_Fluid_Env:
                    return BuildFluidEnvPrefab(recipe, style, matDir, createdMaterials);
                case VfxArchetype.Status_Interaction:
                    return BuildStatusPrefab(recipe, style, matDir, createdMaterials);
                default:
                    return BuildBurstPrefab(recipe, style, matDir, persistedRampTex, createdMaterials);
            }
        }

        private static GameObject BuildBurstPrefab(
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            string matDir,
            Texture2D rampTex,
            List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();
            dir.oneShotDuration = recipe.totalOneShotDuration;
            dir.enableMicroShake = true;
            dir.microShakeAmplitude = 0.055f;
            dir.microShakeStartSeconds = 0f;
            dir.microShakeWindowSeconds = 0.16f;

            // Compute module-driven proportions (honoring recipe's exact decal-to-primary spatial lock!)
            float primaryRadius = FindModuleRadius(recipe, VfxMassRole.Primary, null, 1.50f);
            float decalRadius = FindModuleRadius(recipe, null, VfxModuleCategory.Ground_Decal_Overlay, primaryRadius * 1.15f);
            float ratioToRef = Mathf.Clamp(primaryRadius / 1.50f, 0.55f, 2.20f);
            float decalRatio = Mathf.Clamp(decalRadius / Mathf.Max(0.05f, primaryRadius), 1.0f, 1.3f);

            var flashMod = FindModule(recipe, VfxModuleCategory.Anticipation_FlashCore);
            var fluidMod = FindModule(recipe, VfxModuleCategory.Fluid_Volume_6Way);
            var decalMod = FindModule(recipe, VfxModuleCategory.Ground_Decal_Overlay);
            var shockMod = FindModule(recipe, VfxModuleCategory.Mesh_Erosion_Scroll);
            var debrisMod = FindModule(recipe, VfxModuleCategory.Debris_Embers_Swarm);

            // 1. Core Flash Billboard
            var flashQuad = CreateNoColliderQuad("Burst_00_FlashCore", root.transform, new Vector3(0f, 0.85f * Mathf.Lerp(1f, ratioToRef, 0.35f), 0f));
            var flashMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_Flash.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("01_RawCC0/kenney_particles/flare_01.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseMainAlphaOnly", 1f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_WarpStrength", 0.025f);
                m.SetFloat("_ErosionProgress", 0.02f);
                m.SetFloat("_ErosionSoftness", 0.22f);
                m.SetFloat("_FresnelIntensity", 0f);
                m.SetFloat("_IntersectionIntensity", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, rampTex);
                // Keep ground shockwave wispy & atmospheric rather than sharp cutout
                m.SetFloat("_ErosionSoftness", 0.26f);
            });
            mats.Add(flashMat);
            flashQuad.GetComponent<Renderer>().sharedMaterial = flashMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "CoreFlash",
                targetObject = flashQuad,
                delayMs = (flashMod != null ? flashMod.delaySeconds : 0f) * 1000f,
                durationSeconds = flashMod != null ? flashMod.durationSeconds : 0.28f,
                baseScale = new Vector3(2.85f * Mathf.Lerp(1f, ratioToRef, 0.45f), 2.85f * Mathf.Lerp(1f, ratioToRef, 0.45f), 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.18f, 1.18f), new Keyframe(1f, 0.45f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.18f, 1.18f), new Keyframe(1f, 0.45f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.15f, 1.40f), new Keyframe(0.50f, 0.35f), new Keyframe(1f, 0f)),
                anchorPolicy = flashMod != null ? flashMod.anchorPolicy : VfxAnchorPolicy.OriginWorldUp,
                keepBillboardFacingCamera = true
            });

            // 2. 2K Organic Ground Crater Decal (Spatial Lock strictly matching recipe ratio 1.0~1.3x)
            var craterQuad = CreateNoColliderQuad("Burst_01_GroundCraterDecal", root.transform, new Vector3(0f, 0.025f, 0f));
            craterQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var craterMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_CraterDecal.mat", "VFXForge/URP17/GroundCraterDecal", m =>
            {
                m.SetTexture("_BaseMap", LoadPoolTex("05_Decals/vfx_decal_crater_albedo_alpha_2k.png"));
                m.SetTexture("_EmissiveMap", LoadPoolTex("05_Decals/vfx_decal_crater_emissive_2k.png"));
                m.SetTexture("_NormalMap", LoadPoolTex("05_Decals/vfx_decal_crater_normal_2k.png"));
                m.SetFloat("_NormalStrength", 1.1f);
                m.SetFloat("_EmissionIntensity", 2.2f);
                m.SetFloat("_RadialFade", 0.90f);
                BakeStyleOntoMaterial(m, style, rampTex);
            });
            mats.Add(craterMat);
            craterQuad.GetComponent<Renderer>().sharedMaterial = craterMat;

            float visualPrimaryDiam = 3.0f * Mathf.Lerp(1f, ratioToRef, 0.55f);
            float visualDecalDiam = visualPrimaryDiam * decalRatio;
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "GroundCraterDecal",
                targetObject = craterQuad,
                delayMs = (decalMod != null ? decalMod.delaySeconds : 0.02f) * 1000f,
                durationSeconds = decalMod != null ? decalMod.durationSeconds : 1.56f,
                baseScale = new Vector3(visualDecalDiam, visualDecalDiam, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.18f, 0.95f), new Keyframe(0.55f, 0.35f), new Keyframe(1f, 0.08f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.05f, 0.95f), new Keyframe(0.72f, 0.85f), new Keyframe(1f, 0f)),
                anchorPolicy = decalMod != null ? decalMod.anchorPolicy : VfxAnchorPolicy.ImpactSurfaceAligned,
                normalOffset = decalMod != null ? decalMod.normalOffset : 0.025f,
                alignQuadNormalToSurface = true
            });

            // 3. Soft 360-deg Organic Eroding Ground Shockwave
            var shockGo = CreateNoColliderQuad("Burst_02_GroundShockwave", root.transform, new Vector3(0f, 0.045f, 0f));
            shockGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var shockMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_Shockwave.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_magic_ring_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetVector("_NoiseScroll", new Vector4(2.8f, 2.8f, 0.45f, -0.55f));
                m.SetVector("_DistortScroll", new Vector4(2.2f, 2.2f, -0.35f, 0.45f));
                m.SetFloat("_WarpStrength", 0.14f);
                m.SetFloat("_ErosionSoftness", 0.24f);
                m.SetFloat("_EdgeGlowWidth", 0.18f);
                m.SetFloat("_FresnelIntensity", 0f);
                m.SetFloat("_IntersectionIntensity", 0f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, rampTex);
                // Keep ground shockwave wispy & atmospheric rather than sharp cutout
                m.SetFloat("_ErosionSoftness", 0.26f);
            });
            mats.Add(shockMat);
            shockGo.GetComponent<Renderer>().sharedMaterial = shockMat;

            float shockDiam = visualDecalDiam * 1.18f;
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "GroundShockwave",
                targetObject = shockGo,
                delayMs = (shockMod != null ? shockMod.delaySeconds : 0.02f) * 1000f,
                durationSeconds = shockMod != null ? shockMod.durationSeconds : 0.44f,
                baseScale = new Vector3(shockDiam, shockDiam, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.40f, 0.90f), new Keyframe(1f, 1.18f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.40f, 0.90f), new Keyframe(1f, 1.18f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.20f), new Keyframe(0.45f, 0.46f), new Keyframe(1f, 0.90f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.32f, 0.45f), new Keyframe(1f, 0f)),
                anchorPolicy = shockMod != null ? shockMod.anchorPolicy : VfxAnchorPolicy.ImpactSurfaceAligned,
                normalOffset = 0.045f,
                alignQuadNormalToSurface = true
            });

            // 4. Primary EmberGen 2K 6-Way + Optical Flow Hero Plume
            var expQuad = CreateNoColliderQuad("Burst_03_EmberGen6Way_Hero", root.transform, new Vector3(0f, 1.18f * Mathf.Lerp(1f, ratioToRef, 0.35f), 0f));
            var expMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_6WayHero.mat", "VFXForge/URP17/6WayLitMV", m =>
            {
                string p = "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp";
                m.SetTexture("_RLTMap", LoadPoolTex($"{p}_6way_rlt.png"));
                m.SetTexture("_BBFMap", LoadPoolTex($"{p}_6way_bbf.png"));
                m.SetTexture("_FireAlphaMap", LoadPoolTex($"{p}_fire_alpha.png"));
                m.SetTexture("_TempMap", LoadPoolTex($"{p}_temp.png"));
                m.SetTexture("_MVMap", LoadPoolTex($"{p}_mv.png"));
                m.SetFloat("_UseFireAlphaMap", 1f);
                m.SetVector("_FlipbookGrid", new Vector4(8f, 8f, 0f, 0f));
                m.SetFloat("_MotionVectorStrength", 0.040f);
                m.SetFloat("_FlipMotionVectorY", 1f);
                m.SetFloat("_AmbientStrength", 0.82f);
                m.SetFloat("_LightingResponse", style != null ? style.lightingResponse : 1.55f);
                m.SetFloat("_InternalScatter", 0.55f);
                m.SetFloat("_TempThreshold", 0.06f);
                m.SetFloat("_TempGamma", 1.25f);
                m.SetFloat("_SoftParticleFade", 0.42f);
                m.SetFloat("_EnableSoftParticles", 1f);
                BakeStyleOntoMaterial(m, style, rampTex);
            });
            mats.Add(expMat);
            expQuad.GetComponent<Renderer>().sharedMaterial = expMat;

            float expScale = 4.35f * Mathf.Lerp(1f, ratioToRef, 0.45f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "EmberGen6WayHero",
                targetObject = expQuad,
                delayMs = (fluidMod != null ? fluidMod.delaySeconds : 0.03f) * 1000f,
                durationSeconds = fluidMod != null ? fluidMod.durationSeconds : 1.54f,
                baseScale = new Vector3(expScale, expScale, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.78f), new Keyframe(0.16f, 1.02f), new Keyframe(0.65f, 1.14f), new Keyframe(1f, 1.22f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.74f), new Keyframe(0.16f, 1.02f), new Keyframe(0.65f, 1.16f), new Keyframe(1f, 1.24f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalPosition = true,
                startLocalPosition = new Vector3(0f, 1.16f * Mathf.Lerp(1f, ratioToRef, 0.35f), 0f),
                endLocalPosition = new Vector3(0f, 1.62f * Mathf.Lerp(1f, ratioToRef, 0.35f), 0f),
                positionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f),
                driveFlipbookProgress = true,
                flipbookProgressCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(0.22f, 0.28f), new Keyframe(0.62f, 0.68f), new Keyframe(1f, 0.99f)),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(new Keyframe(0f, 1.15f), new Keyframe(0.16f, 1.05f), new Keyframe(0.36f, 0.58f), new Keyframe(0.60f, 0.16f), new Keyframe(1f, 0f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 1.22f), new Keyframe(0.68f, 1.18f), new Keyframe(0.88f, 0.55f), new Keyframe(1f, 0f)),
                anchorPolicy = fluidMod != null ? fluidMod.anchorPolicy : VfxAnchorPolicy.ImpactNormalBurst,
                billboardMode = fluidMod != null ? fluidMod.billboardMode : VfxBillboardMode.CameraFacingWorldUp,
                flipbookOriginUvY = fluidMod != null ? fluidMod.flipbookOriginUvY : 0.21f,
                keepBillboardFacingCamera = true
            });

            // 5. Basalt Debris Rocks (9 chunks <= 1650 tris)
            var rockMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_DebrisRock.mat", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.20f, 0.18f, 0.22f, 1f));
                m.SetFloat("_Smoothness", 0.22f);
            });
            mats.Add(rockMat);
            var debrisGo = CreateBasaltDebrisParticles(root.transform, new Vector3(0f, 0.25f, 0f), 8, rockMat);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "BasaltDebris",
                targetObject = debrisGo,
                delayMs = (debrisMod != null ? debrisMod.delaySeconds : 0.04f) * 1000f,
                durationSeconds = debrisMod != null ? debrisMod.durationSeconds : 1.45f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                anchorPolicy = VfxAnchorPolicy.ImpactReflectHemisphere
            });

            // 6. High-Contrast Flying Sparks
            var sparkMat = CreateAndPersistAdditiveParticleMat($"{matDir}/Mat_{recipe.recipeId}_Sparks.mat", LoadPoolTex("01_RawCC0/kenney_particles/spark_01.png"), style);
            mats.Add(sparkMat);
            var sparksGo = CreateSparkParticles("Burst_05_EmberSparks", root.transform, new Vector3(0f, 0.35f, 0f), sparkMat, 52, 4.2f, 8.2f, 0.85f, 1.45f, 0.12f, style);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "EmberSparks",
                targetObject = sparksGo,
                delayMs = 40f,
                durationSeconds = 1.35f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                anchorPolicy = VfxAnchorPolicy.ImpactReflectHemisphere
            });

            // 7. Transient Dynamic Point Light
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.25f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style != null ? style.transientLightColor : new Color(1f, 0.55f, 0.2f, 1f);
            dir.peakLightIntensity = 18.0f;
            dir.lightRange = 10.5f;
            dir.lightFlickerAmount = 0.14f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.035f, 1f), new Keyframe(0.22f, 0.28f), new Keyframe(0.50f, 0.06f), new Keyframe(1f, 0f));

            return root;
        }

        private static GameObject BuildSlashPrefab(
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            string matDir,
            List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            root.transform.localRotation = Quaternion.Euler(-16f, -35f, -14f);

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();
            dir.oneShotDuration = recipe.totalOneShotDuration;
            dir.enableMicroShake = true;
            dir.microShakeAmplitude = 0.04f;
            dir.microShakeStartSeconds = 0.04f;
            dir.microShakeWindowSeconds = 0.12f;

            float arcDeg = recipe.defaultParameters.HasOverride(VfxParameterMask.ArcAngleDegrees)
                ? recipe.defaultParameters.arcAngleDegrees
                : 240f;
            string mainMesh = arcDeg <= 190f ? "03_Meshes/vfx_mesh_slash_arc_180.obj" : "03_Meshes/vfx_mesh_slash_arc_240.obj";
            var mainMod = FindModule(recipe, VfxModuleCategory.Mesh_Erosion_Scroll);
            var accentMod = FindModule(recipe, VfxModuleCategory.Ribbon_Trail_Arc);
            var sparkMod = FindModule(recipe, VfxModuleCategory.Debris_Embers_Swarm);

            // 1. Primary 240-deg Heavy Blade Arc (192 tris)
            var mainSlashGo = CreatePoolMeshObject("Slash_01_MainArc", mainMesh, root.transform, Vector3.zero);
            var slashMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_SlashMain.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseSlashRGBA", 1f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetVector("_NoiseScroll", new Vector4(3.0f, 1.5f, -2.4f, 0.35f));
                m.SetVector("_DistortScroll", new Vector4(2.2f, 1.8f, -1.8f, -0.4f));
                m.SetFloat("_WarpStrength", style != null ? style.distortionStrength : 0.065f);
                m.SetFloat("_ErosionSoftness", style != null ? style.erosionSoftness : 0.08f);
                m.SetFloat("_EdgeGlowWidth", 0.18f);
                m.SetFloat("_FresnelIntensity", 0.25f);
                m.SetFloat("_IntersectionIntensity", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(slashMat);
            mainSlashGo.GetComponent<Renderer>().sharedMaterial = slashMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "MainSlashArc",
                targetObject = mainSlashGo,
                delayMs = (mainMod != null ? mainMod.delaySeconds : 0f) * 1000f,
                durationSeconds = mainMod != null ? mainMod.durationSeconds : 0.84f,
                baseScale = new Vector3(2.05f, 1.75f, 2.05f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.84f), new Keyframe(0.18f, 1.02f), new Keyframe(1f, 1.10f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.84f), new Keyframe(0.18f, 1.02f), new Keyframe(1f, 1.10f)),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(0f, -20f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 52f, 0f),
                driveShaderCurves = true,
                sweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.20f, 1.22f), new Keyframe(1f, 1.25f)),
                sweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.18f), new Keyframe(0.22f, -0.10f), new Keyframe(0.86f, 1.02f), new Keyframe(1f, 1.22f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.25f, 0.08f), new Keyframe(0.68f, 0.42f), new Keyframe(1f, 0.95f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.15f, 1.38f), new Keyframe(0.68f, 0.92f), new Keyframe(1f, 0f)),
                anchorPolicy = mainMod != null ? mainMod.anchorPolicy : VfxAnchorPolicy.AttachSocket
            });

            // 2. Secondary Additive Energy / Crystal Frost Accent Arc (144 tris)
            var accentArcGo = CreatePoolMeshObject("Slash_02_AccentArc180", "03_Meshes/vfx_mesh_slash_arc_180.obj", root.transform, new Vector3(0f, 0.05f, 0f));
            var accentMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_SlashAccent.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_voronoi_caustics_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseSlashRGBA", 1f);
                m.SetVector("_NoiseScroll", new Vector4(3.5f, 2.0f, -3.0f, 0.5f));
                m.SetFloat("_WarpStrength", 0.05f);
                m.SetFloat("_ErosionSoftness", style != null ? Mathf.Max(0.03f, style.erosionSoftness * 0.8f) : 0.06f);
                m.SetFloat("_FresnelIntensity", 0f);
                m.SetFloat("_IntersectionIntensity", 0f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(accentMat);
            accentArcGo.GetComponent<Renderer>().sharedMaterial = accentMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "AccentSlashArc180",
                targetObject = accentArcGo,
                delayMs = (accentMod != null ? accentMod.delaySeconds : 0.02f) * 1000f,
                durationSeconds = accentMod != null ? accentMod.durationSeconds : 0.72f,
                baseScale = new Vector3(2.15f, 1.55f, 2.15f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.25f, 1.06f), new Keyframe(1f, 1.14f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.25f, 1.06f), new Keyframe(1f, 1.14f)),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(0f, -12f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 62f, 0f),
                driveShaderCurves = true,
                sweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.22f, 1.25f), new Keyframe(1f, 1.25f)),
                sweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.15f), new Keyframe(0.25f, 0.05f), new Keyframe(1f, 1.20f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(0.45f, 0.22f), new Keyframe(1f, 0.90f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.38f, 1.05f), new Keyframe(1f, 0f)),
                anchorPolicy = accentMod != null ? accentMod.anchorPolicy : VfxAnchorPolicy.AttachSocket
            });

            // 3. Tangential Arc Sparks (36 particles = 72 tris -> Total Slash Tris = 192 + 144 + 72 = 408 <= 600 & low VRAM!)
            var sparkMat = CreateAndPersistAdditiveParticleMat($"{matDir}/Mat_{recipe.recipeId}_SlashSparks.mat", LoadPoolTex("01_RawCC0/kenney_particles/spark_05.png"), style);
            mats.Add(sparkMat);
            var slashSparks = CreateArcSlashSparks(root.transform, sparkMat, 36, arcDeg, style);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "SlashArcSparks",
                targetObject = slashSparks,
                delayMs = (sparkMod != null ? sparkMod.delaySeconds : 0.03f) * 1000f,
                durationSeconds = sparkMod != null ? sparkMod.durationSeconds : 0.84f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                anchorPolicy = sparkMod != null ? sparkMod.anchorPolicy : VfxAnchorPolicy.AttachSocket
            });

            // 4. Sweeping Transient Point Light
            var lightAnchor = new GameObject("Slash_LightSweepTarget");
            lightAnchor.transform.SetParent(root.transform, false);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "LightSweepAnchor",
                targetObject = lightAnchor,
                delayMs = 0f,
                durationSeconds = 0.55f,
                baseScale = Vector3.one,
                animateLocalPosition = true,
                startLocalPosition = new Vector3(-1.4f, 0.1f, -1.2f),
                endLocalPosition = new Vector3(1.6f, 0.2f, 1.1f),
                positionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f)
            });

            var ptLight = CreateTransientLight(root.transform, Vector3.zero);
            dir.transientLight = ptLight;
            dir.lightFollowTarget = lightAnchor.transform;
            dir.lightColor = style != null ? style.transientLightColor : new Color(0.45f, 0.85f, 1f, 1f);
            dir.peakLightIntensity = 15.0f;
            dir.lightRange = 8.5f;
            dir.lightPulseCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.14f, 1f), new Keyframe(0.55f, 0.25f), new Keyframe(1f, 0f));

            return root;
        }

        private static GameObject BuildZonePrefab(VfxRecipeAsset recipe, BoundedStyleProfile style, string matDir, List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();
            dir.enableMicroShake = false;

            float totalDur = recipe.GetRecommendedCaptureDuration();
            float primaryRadius = FindModuleRadius(recipe, VfxMassRole.Primary, null, 1.75f);
            float decalRadius = FindModuleRadius(recipe, null, VfxModuleCategory.Ground_Decal_Overlay, primaryRadius * 1.15f);
            float decalDiam = decalRadius * 2f;

            // Ground rune ring
            var ringQuad = CreateNoColliderQuad("Zone_01_OuterRunes", root.transform, new Vector3(0f, 0.035f, 0f));
            ringQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ringMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_OuterRunes.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_outer_runes_2k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseMainAlphaOnly", 1f);
                m.SetFloat("_WarpStrength", 0.01f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(ringMat);
            ringQuad.GetComponent<Renderer>().sharedMaterial = ringMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OuterRunes",
                targetObject = ringQuad,
                delayMs = 0f,
                durationSeconds = totalDur,
                baseScale = new Vector3(decalDiam, decalDiam, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 16f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0.95f), new Keyframe(0.78f, 0.95f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.ImpactSurfaceAligned,
                normalOffset = 0.035f
            });

            // Shield Dome
            var domeGo = CreatePoolMeshObject("Zone_02_ShieldDome", "03_Meshes/vfx_mesh_shield_dome.obj", root.transform, Vector3.zero);
            var domeMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_ShieldDome.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_hex_shield_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_FresnelIntensity", 2.4f);
                m.SetFloat("_IntersectionIntensity", 1.8f);
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(domeMat);
            domeGo.GetComponent<Renderer>().sharedMaterial = domeMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ShieldDome",
                targetObject = domeGo,
                delayMs = 100f,
                durationSeconds = Mathf.Max(0.2f, totalDur - 0.1f),
                baseScale = new Vector3(primaryRadius, primaryRadius, primaryRadius),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.85f), new Keyframe(0.78f, 0.85f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.OriginWorldUp
            });

            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.2f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style != null ? style.transientLightColor : Color.cyan;
            dir.peakLightIntensity = 12f;
            dir.lightRange = 8f;
            return root;
        }

        private static GameObject BuildProjectilePrefab(VfxRecipeAsset recipe, BoundedStyleProfile style, string matDir, Texture2D rampTex, List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();

            var boltGo = CreatePoolMeshObject("Proj_01_BoltBeam", "03_Meshes/vfx_mesh_beam_cylinder.obj", root.transform, Vector3.zero);
            var boltMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_Bolt.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_slash_streak_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, rampTex);
                // Keep ground shockwave wispy & atmospheric rather than sharp cutout
                m.SetFloat("_ErosionSoftness", 0.26f);
            });
            mats.Add(boltMat);
            boltGo.GetComponent<Renderer>().sharedMaterial = boltMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ProjectileBolt",
                targetObject = boltGo,
                delayMs = recipe.castPhaseDuration * 1000f,
                durationSeconds = recipe.travelPhaseDuration,
                baseScale = new Vector3(0.45f, 0.45f, 1.2f),
                animateLocalPosition = true,
                startLocalPosition = new Vector3(-2f, 1.1f, 0f),
                endLocalPosition = new Vector3(2f, 1.1f, 0f),
                anchorPolicy = VfxAnchorPolicy.TravelAxisAligned
            });

            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.1f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style != null ? style.transientLightColor : Color.white;
            dir.peakLightIntensity = 14f;
            dir.lightRange = 8f;
            return root;
        }

        private static GameObject BuildFluidEnvPrefab(VfxRecipeAsset recipe, BoundedStyleProfile style, string matDir, List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();
            dir.enableMicroShake = false;

            float totalDur = recipe.GetRecommendedCaptureDuration();
            var funnelGo = CreatePoolMeshObject("Fluid_01_TornadoCone", "03_Meshes/vfx_mesh_tornado_cone.obj", root.transform, Vector3.zero);
            var funnelMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_Tornado.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes_5_6/vfx_tornado_swirl_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(funnelMat);
            funnelGo.GetComponent<Renderer>().sharedMaterial = funnelMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "TornadoFunnel",
                targetObject = funnelGo,
                delayMs = 0f,
                durationSeconds = totalDur,
                baseScale = new Vector3(1.4f, 2.2f, 1.4f),
                animateLocalRotation = true,
                rotationEulerPerSecond = new Vector3(0f, 160f, 0f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.80f, 1f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.OriginWorldUp
            });

            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.5f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style != null ? style.transientLightColor : Color.cyan;
            dir.peakLightIntensity = 12f;
            dir.lightRange = 9f;
            return root;
        }

        private static GameObject BuildStatusPrefab(VfxRecipeAsset recipe, BoundedStyleProfile style, string matDir, List<Material> mats)
        {
            var root = new GameObject($"PF_{recipe.recipeId}");
            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.activeStyleProfile = style;
            dir.defaultParameters = recipe.defaultParameters;
            dir.SyncFromRecipe();
            dir.enableMicroShake = false;

            float totalDur = recipe.GetRecommendedCaptureDuration();
            var pillarGo = CreatePoolMeshObject("Status_01_PillarFlared", "03_Meshes/archetypes_5_6/vfx_mesh_pillar_flared.obj", root.transform, Vector3.zero);
            var pillarMat = CreateAndPersistMaterial($"{matDir}/Mat_{recipe.recipeId}_Pillar.mat", "VFXForge/URP17/ArchetypeMeshErosion", m =>
            {
                m.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes_5_6/vfx_pillar_beam_1k.png"));
                m.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
                m.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
                m.SetFloat("_UseManualTime", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                BakeStyleOntoMaterial(m, style, null);
            });
            mats.Add(pillarMat);
            pillarGo.GetComponent<Renderer>().sharedMaterial = pillarMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "StatusPillar",
                targetObject = pillarGo,
                delayMs = 0f,
                durationSeconds = totalDur,
                baseScale = new Vector3(1.25f, 2.4f, 1.25f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.80f, 1f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.OriginWorldUp
            });

            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.4f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style != null ? style.transientLightColor : Color.magenta;
            dir.peakLightIntensity = 12f;
            dir.lightRange = 8f;
            return root;
        }

        // =========================================================================
        // LAYER 7 RUNTIME VERIFICATION + 20FPS CAPTURE ON SAVED PREFAB
        // =========================================================================

        private static void VerifyAndCaptureSavedPrefab(
            VfxCompileResult result,
            string prefabPath,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            int triLimit,
            int particleLimit,
            int batchLimit,
            float vramLimit,
            bool captureFrames,
            string outputDir)
        {
            result.verifyExecuted = true;
            _consoleErrorCounter = 0;
            Application.logMessageReceived += OnLogMessageReceived;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            VfxShowcaseArenaRig arena = null;
            GameObject instance = null;

            try
            {
                ArenaCameraMode camMode = (recipe.archetype == VfxArchetype.Zone_Shield_Aura ||
                                           recipe.archetype == VfxArchetype.Continuous_Fluid_Env ||
                                           recipe.archetype == VfxArchetype.Status_Interaction)
                    ? ArenaCameraMode.ActionThirdPerson_3Quarter
                    : ArenaCameraMode.IsometricARPG_50Deg;

                float camDistMult = recipe.archetype == VfxArchetype.Burst_Impact ? 1.12f : 1.06f;
                arena = VfxShowcaseArenaBuilder.BuildArena(ArenaLightingMode.DarkGothicDungeon, camMode);
                arena.ApplyCamera(camMode, camDistMult);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    AddError(result, "M2_PREFAB_LOAD_FAILED", "prefab", $"Could not load saved prefab '{prefabPath}'.");
                    result.layer7Passed = false;
                    return;
                }

                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (recipe.archetype == VfxArchetype.Slash_Trail)
                {
                    instance.transform.position = new Vector3(0f, 1.05f, 0f);
                }
                else
                {
                    instance.transform.position = Vector3.zero;
                }

                var dir = instance.GetComponent<VfxDirectorController>();
                dir.billboardCamera = arena.mainCamera;

                // Ensure any non-anchored billboards face the showcase camera cleanly
                foreach (var cue in dir.cues)
                {
                    if (cue != null && cue.targetObject != null && cue.keepBillboardFacingCamera)
                    {
                        FaceCamera(cue.targetObject.transform, arena.mainCamera);
                    }
                }

                if (style != null)
                {
                    dir.ApplyBoundedStyle(style, out _);
                }

                dir.Play(); // Applies defaultParameters automatically

                float tempo = recipe.defaultParameters.HasOverride(VfxParameterMask.TempoScale)
                    ? Mathf.Clamp(recipe.defaultParameters.tempoScale, 0.2f, 4.0f)
                    : (style != null ? style.tempoScale : 1.0f);
                float baseDuration = Mathf.Max(0.4f, recipe.GetRecommendedCaptureDuration());
                float effectiveDuration = Mathf.Clamp(baseDuration / Mathf.Max(0.25f, tempo), 0.5f, 4.0f);

                const int width = 512;
                const int height = 512;
                const int fps = 20;
                int totalFrames = Mathf.Max(16, Mathf.CeilToInt(effectiveDuration * fps));

                string framesDir = Path.Combine(outputDir, "frames");
                if (captureFrames)
                {
                    if (Directory.Exists(framesDir))
                    {
                        foreach (var f in Directory.GetFiles(framesDir, "frame_*.png")) File.Delete(f);
                    }
                    Directory.CreateDirectory(framesDir);
                }

                var cam = arena.mainCamera;
                Vector3 baseCamPos = cam.transform.position;
                RenderTexture rt = null;
                Texture2D tex = null;
                RenderTexture prevActive = RenderTexture.active;

                if (captureFrames)
                {
                    rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    rt.Create();
                    tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    cam.targetTexture = rt;
                }

                int peakTris = 0;
                int peakParticles = 0;
                int peakBatches = 0;
                float peakVram = 0f;
                int peakPink = 0;
                var lifetimeTextures = new HashSet<Texture>();
                var particleSystems = instance.GetComponentsInChildren<ParticleSystem>(true);

                try
                {
                    for (int frame = 0; frame < totalFrames; frame++)
                    {
                        float t = (frame / (float)fps) * tempo;
                        dir.SimulateAt(t);

                        foreach (var cue in dir.cues)
                        {
                            if (cue != null && cue.targetObject != null && cue.keepBillboardFacingCamera)
                            {
                                FaceCamera(cue.targetObject.transform, cam);
                            }
                        }

                        cam.transform.position = baseCamPos + dir.CurrentCameraShakeOffset;

                        int activeNow = 0;
                        for (int p = 0; p < particleSystems.Length; p++)
                        {
                            if (particleSystems[p] != null && particleSystems[p].gameObject.activeInHierarchy)
                                activeNow += particleSystems[p].particleCount;
                        }

                        var eval = PerformanceBudgetGate.Evaluate(instance, recipe.archetype, activeNow, _consoleErrorCounter);
                        peakTris = Mathf.Max(peakTris, eval.totalTriangles);
                        peakParticles = Mathf.Max(peakParticles, eval.activeParticlesPeak);
                        peakBatches = Mathf.Max(peakBatches, eval.estimatedBatches);
                        peakVram = Mathf.Max(peakVram, eval.estimatedTextureVramMB);
                        peakPink = Mathf.Max(peakPink, eval.pinkErrorMaterialCount);

                        var renderers = instance.GetComponentsInChildren<Renderer>(true);
                        for (int r = 0; r < renderers.Length; r++)
                        {
                            var ren = renderers[r];
                            if (ren == null || !ren.enabled || !ren.gameObject.activeInHierarchy) continue;
                            foreach (var m in ren.sharedMaterials)
                            {
                                if (m == null || m.shader == null) continue;
                                foreach (var prop in m.GetTexturePropertyNames())
                                {
                                    var tx = m.GetTexture(prop);
                                    if (tx != null) lifetimeTextures.Add(tx);
                                }
                            }
                        }

                        if (captureFrames)
                        {
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                            tex.Apply();
                            File.WriteAllBytes(Path.Combine(framesDir, $"frame_{frame:D4}.png"), tex.EncodeToPNG());
                        }
                    }

                    long unionBytes = 0;
                    foreach (var tx in lifetimeTextures)
                    {
                        if (tx == null) continue;
                        long sz = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tx);
                        if (sz <= 0) sz = (long)tx.width * tx.height * 4L;
                        unionBytes += sz;
                    }
                    float unionMB = (float)Math.Round(unionBytes / (1024.0 * 1024.0), 3);
                    peakVram = Mathf.Max(peakVram, unionMB);
                }
                finally
                {
                    if (captureFrames)
                    {
                        cam.transform.position = baseCamPos;
                        cam.targetTexture = null;
                        RenderTexture.active = prevActive;
                        rt.Release();
                        UnityEngine.Object.DestroyImmediate(rt);
                        UnityEngine.Object.DestroyImmediate(tex);
                    }
                }

                result.captureExecuted = captureFrames;
                result.framesDirectory = captureFrames ? framesDir : string.Empty;
                result.frameCount = totalFrames;
                result.fps = fps;
                result.durationSeconds = effectiveDuration;
                result.peakTriangles = peakTris;
                result.peakActiveParticles = peakParticles;
                result.peakEstimatedBatches = peakBatches;
                result.peakTextureVramMB = peakVram;
                result.pinkMaterialCount = peakPink;
                result.consoleErrorCount = _consoleErrorCounter;

                AddBudgetCheck(result, "Triangles", $"{peakTris}", $"<= {triLimit}", peakTris <= triLimit);
                AddBudgetCheck(result, "ActiveParticlesPeak", $"{peakParticles}", $"<= {particleLimit}", peakParticles <= particleLimit);
                AddBudgetCheck(result, "EstimatedBatches", $"{peakBatches}", $"<= {batchLimit}", peakBatches <= batchLimit);
                AddBudgetCheck(result, "TextureVRAM_MB", $"{peakVram:F2}", $"<= {vramLimit:F1}", peakVram <= vramLimit);
                AddBudgetCheck(result, "PinkErrorMaterials", $"{peakPink}", "== 0", peakPink == 0);
                AddBudgetCheck(result, "ConsoleErrors", $"{_consoleErrorCounter}", "== 0", _consoleErrorCounter == 0);

                bool allPass = true;
                foreach (var chk in result.budgetChecks)
                {
                    if (!chk.passed)
                    {
                        allPass = false;
                        AddError(result, "L7_BUDGET_FAIL", chk.metric, $"{chk.metric} actual={chk.actual} violated limit {chk.limit}.");
                    }
                }
                result.layer7Passed = allPass;
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessageReceived;
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                if (arena != null) UnityEngine.Object.DestroyImmediate(arena.gameObject);
            }
        }

        // =========================================================================
        // LOW-LEVEL ASSET & MATERIAL HELPERS
        // =========================================================================

        private static BoundedStyleProfile SaveOrUpdateStyle(string path, BoundedStyleProfile src)
        {
            var existing = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(path);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<BoundedStyleProfile>();
                CopyStyleFields(src, existing);
                AssetDatabase.CreateAsset(existing, path);
            }
            else
            {
                CopyStyleFields(src, existing);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        private static VfxRecipeAsset SaveOrUpdateRecipe(string path, VfxRecipeAsset src, BoundedStyleProfile persistedStyle)
        {
            var existing = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(path);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<VfxRecipeAsset>();
                CopyRecipeFields(src, existing, persistedStyle);
                AssetDatabase.CreateAsset(existing, path);
            }
            else
            {
                CopyRecipeFields(src, existing, persistedStyle);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        private static void CopyStyleFields(BoundedStyleProfile src, BoundedStyleProfile dst)
        {
            dst.profileId = src.profileId;
            dst.displayName = src.displayName;
            dst.styleFamily = src.styleFamily;
            dst.emissiveGradient = src.emissiveGradient;
            dst.primaryHdrColor = src.primaryHdrColor;
            dst.secondaryHdrColor = src.secondaryHdrColor;
            dst.coreHotHdrColor = src.coreHotHdrColor;
            dst.smokeAlbedoTint = src.smokeAlbedoTint;
            dst.smokeShadowTint = src.smokeShadowTint;
            dst.decalAlbedoTint = src.decalAlbedoTint;
            dst.transientLightColor = src.transientLightColor;
            dst.particleAccentColor = src.particleAccentColor;
            dst.forceTempRampOn6Way = src.forceTempRampOn6Way;
            dst.recolorParticles = src.recolorParticles;
            dst.erosionSoftness = src.erosionSoftness;
            dst.distortionStrength = src.distortionStrength;
            dst.lightingResponse = src.lightingResponse;
            dst.heatEmissionIntensity = src.heatEmissionIntensity;
            dst.tempoScale = src.tempoScale;
        }

        private static void CopyRecipeFields(VfxRecipeAsset src, VfxRecipeAsset dst, BoundedStyleProfile persistedStyle)
        {
            dst.recipeId = src.recipeId;
            dst.displayName = src.displayName;
            dst.archetype = src.archetype;
            dst.lifecycleMode = src.lifecycleMode;
            dst.styleFamily = src.styleFamily;
            dst.totalOneShotDuration = src.totalOneShotDuration;
            dst.startPhaseDuration = src.startPhaseDuration;
            dst.loopPreviewDuration = src.loopPreviewDuration;
            dst.endPhaseDuration = src.endPhaseDuration;
            dst.castPhaseDuration = src.castPhaseDuration;
            dst.travelPhaseDuration = src.travelPhaseDuration;
            dst.impactPhaseDuration = src.impactPhaseDuration;
            dst.defaultStyleProfile = persistedStyle;
            dst.defaultParameters = src.defaultParameters;
            dst.exposedParameters = new List<string>(src.exposedParameters);
            dst.modules = new List<VfxSubEffectModule>();
            foreach (var m in src.modules)
            {
                dst.modules.Add(CloneModule(m, src.styleFamily));
            }
        }

        private static VfxSubEffectModule CloneModule(VfxSubEffectModule m, VfxStyleFamily familyOverride)
        {
            return new VfxSubEffectModule
            {
                moduleId = m.moduleId,
                displayName = m.displayName,
                category = m.category,
                carrier = m.carrier,
                massRole = m.massRole,
                styleFamily = familyOverride,
                modulePrefab = m.modulePrefab,
                mountSlot = m.mountSlot,
                anchorPolicy = m.anchorPolicy,
                billboardMode = m.billboardMode,
                flipbookOriginUvY = m.flipbookOriginUvY,
                normalPivotBias = m.normalPivotBias,
                lateThermalUpdraft = m.lateThermalUpdraft,
                normalOffset = m.normalOffset,
                localPositionOffset = m.localPositionOffset,
                localEulerOffset = m.localEulerOffset,
                baseScale = m.baseScale,
                nominalRadius = m.nominalRadius,
                delaySeconds = m.delaySeconds,
                durationSeconds = m.durationSeconds,
                participatesInLoop = m.participatesInLoop,
                triggerOnlyOnImpact = m.triggerOnlyOnImpact,
                styleChannelSlot = m.styleChannelSlot,
                acceptsBoundedStyleOverride = m.acceptsBoundedStyleOverride,
                exclusiveGroupTag = m.exclusiveGroupTag
            };
        }

        private static Material CreateAndPersistMaterial(string assetPath, string shaderName, Action<Material> configure)
        {
            var shader = VfxAutoMaterializer.FindShaderForActivePipeline(shaderName);
            bool persist = !string.IsNullOrWhiteSpace(assetPath) &&
                           assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);
            if (!persist)
            {
                string matName = string.IsNullOrWhiteSpace(assetPath)
                    ? "TransientVfxMat"
                    : Path.GetFileNameWithoutExtension(assetPath);
                var transient = new Material(shader) { name = matName };
                configure?.Invoke(transient);
                return transient;
            }
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                existing.shader = shader;
                configure?.Invoke(existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
            configure?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, assetPath);
            return AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        }

        private static Material CreateAndPersistAdditiveParticleMat(string assetPath, Texture2D tex, BoundedStyleProfile style)
        {
            return CreateAndPersistMaterial(assetPath, "Universal Render Pipeline/Particles/Unlit", m =>
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", style != null ? style.particleAccentColor : Color.white);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.renderQueue = (int)RenderQueue.Transparent;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ADD");
            });
        }

        private static void BakeStyleOntoMaterial(Material m, BoundedStyleProfile style, Texture2D rampTex)
        {
            if (m == null || style == null) return;
            if (m.HasProperty("_PrimaryColor")) m.SetColor("_PrimaryColor", style.primaryHdrColor);
            if (m.HasProperty("_SecondaryColor")) m.SetColor("_SecondaryColor", style.secondaryHdrColor);
            if (m.HasProperty("_CoreHotColor")) m.SetColor("_CoreHotColor", style.coreHotHdrColor);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", style.primaryHdrColor);
            if (m.HasProperty("_EmissionIntensity")) m.SetFloat("_EmissionIntensity", style.heatEmissionIntensity);
            if (m.HasProperty("_SmokeAlbedo")) m.SetColor("_SmokeAlbedo", style.smokeAlbedoTint);
            if (m.HasProperty("_ShadowTint")) m.SetColor("_ShadowTint", style.smokeShadowTint);
            if (m.HasProperty("_AlbedoTint")) m.SetColor("_AlbedoTint", style.decalAlbedoTint);
            if (m.HasProperty("_LightingResponse")) m.SetFloat("_LightingResponse", style.lightingResponse);
            if (m.HasProperty("_ErosionSoftness")) m.SetFloat("_ErosionSoftness", style.erosionSoftness);
            if (m.HasProperty("_WarpStrength")) m.SetFloat("_WarpStrength", style.distortionStrength);
            if (m.HasProperty("_TempRamp") && rampTex != null)
            {
                m.SetTexture("_TempRamp", rampTex);
                if (m.HasProperty("_UseTempRamp"))
                {
                    m.SetFloat("_UseTempRamp", style.forceTempRampOn6Way ? 1f : 0f);
                }
            }
        }

        private static GameObject CreateNoColliderQuad(string name, Transform parent, Vector3 localPos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static GameObject CreatePoolMeshObject(string name, string poolRelPath, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = LoadPoolMesh(poolRelPath);
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static GameObject CreateBasaltDebrisParticles(Transform parent, Vector3 localPos, int count, Material rockMat)
        {
            var go = new GameObject("Burst_04_BasaltDebrisRocks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.40f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.25f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 1.35f;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 52f;
            shape.radius = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.SetMeshes(new[]
            {
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_01.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_02.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_03.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_04.obj")
            });
            psr.sharedMaterial = rockMat;
            return go;
        }

        private static GameObject CreateSparkParticles(string name, Transform parent, Vector3 localPos, Material sharedMat,
            int count, float minSpeed, float maxSpeed, float minLife, float maxLife, float size, BoundedStyleProfile style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = maxLife + 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.35f);
            main.gravityModifier = 0.65f;
            main.maxParticles = count;
            if (style != null)
            {
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(style.particleAccentColor, Color.white, 0.25f),
                    NormalizeToLdr(style.secondaryHdrColor));
            }

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.70f, 0.65f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.6f;
            psr.velocityScale = 0.12f;
            psr.sharedMaterial = sharedMat;
            return go;
        }

        private static GameObject CreateArcSlashSparks(Transform parent, Material sharedMat, int count, float arcDeg, BoundedStyleProfile style)
        {
            var go = new GameObject("Slash_03_TangentialSparks");
            go.transform.SetParent(parent, false);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.35f;
            main.maxParticles = count;
            if (style != null)
            {
                main.startColor = new ParticleSystem.MinMaxGradient(
                    Color.Lerp(style.particleAccentColor, Color.white, 0.35f),
                    NormalizeToLdr(style.secondaryHdrColor));
            }

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count / 2)), new ParticleSystem.Burst(0.08f, (short)(count - count / 2)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.0f;
            shape.radiusThickness = 0.25f;
            shape.arc = Mathf.Clamp(arcDeg, 30f, 360f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(3.2f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 3.2f;
            psr.velocityScale = 0.14f;
            psr.sharedMaterial = sharedMat;
            return go;
        }

        private static Light CreateTransientLight(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("TransientPointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.intensity = 0f;
            l.range = 8f;
            return l;
        }

        /// <summary>
        /// Dynamically locates the active Unity package root asset path for <c>com.vfxforge.core</c>,
        /// falling back to <c>Packages/com.vfxforge.core</c>.
        /// </summary>
        public static string GetCurrentPackageRootAssetPath()
        {
            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(VfxRecipeJsonCompiler).Assembly);
            if (pkgInfo != null && !string.IsNullOrWhiteSpace(pkgInfo.assetPath))
            {
                return pkgInfo.assetPath.Replace('\\', '/').TrimEnd('/');
            }
            return DefaultPackageRoot;
        }

        /// <summary>
        /// Builds the ordered multi-root candidate list for a pool asset relative or sub-path.
        /// </summary>
        public static List<string> BuildPoolAssetCandidatePaths(string relativeOrSubPath, string packageRootAssetPath)
        {
            var candidates = new List<string>(8);
            if (string.IsNullOrWhiteSpace(relativeOrSubPath))
            {
                return candidates;
            }

            string normalized = relativeOrSubPath.Replace('\\', '/').Trim();
            while (normalized.StartsWith("./", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(2);
            }
            normalized = normalized.TrimStart('/');

            // Priority 1: Direct Assets/... or Packages/... path as provided
            if (normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                AddUniquePath(candidates, normalized);
            }

            // Extract relative path under PoolAssets/ if a prefixed path was provided
            string rel = ExtractPoolRelativeSubPath(normalized);
            string pkgRoot = string.IsNullOrWhiteSpace(packageRootAssetPath)
                ? DefaultPackageRoot
                : packageRootAssetPath.Replace('\\', '/').TrimEnd('/');

            // Priority 2: Active UPM package relative paths
            AddUniquePath(candidates, $"{pkgRoot}/PoolAssets/{rel}");
            AddUniquePath(candidates, $"{pkgRoot}/Samples~/StarterVFX/PoolAssets/{rel}");
            AddUniquePath(candidates, $"{pkgRoot}/Samples/StarterVFX/PoolAssets/{rel}");
            if (!string.Equals(pkgRoot, DefaultPackageRoot, StringComparison.OrdinalIgnoreCase))
            {
                AddUniquePath(candidates, $"{DefaultPackageRoot}/PoolAssets/{rel}");
                AddUniquePath(candidates, $"{DefaultPackageRoot}/Samples~/StarterVFX/PoolAssets/{rel}");
                AddUniquePath(candidates, $"{DefaultPackageRoot}/Samples/StarterVFX/PoolAssets/{rel}");
            }

            // Priority 3a: Project Assets/VFXForge/PoolAssets/<rel>
            AddUniquePath(candidates, $"{LegacyAssetsPoolRoot}/{rel}");

            return candidates;
        }

        /// <summary>
        /// Resolves a PoolAsset relative path or full Unity asset path across:
        /// 1) Direct existing Assets/... or Packages/... path;
        /// 2) Current UPM package root (&lt;packageRoot&gt;/PoolAssets/&lt;rel&gt; and Samples~/StarterVFX/PoolAssets/&lt;rel&gt;);
        /// 3) Project Assets/VFXForge/PoolAssets/&lt;rel&gt; and Assets/Samples/**/PoolAssets/&lt;rel&gt;;
        /// 4) Exact filename + extension match via AssetDatabase.FindAssets across Packages/com.vfxforge.core and Assets/.
        /// </summary>
        public static string ResolvePoolAssetPath(string relativeOrSubPath)
        {
            if (string.IsNullOrWhiteSpace(relativeOrSubPath))
            {
                return null;
            }

            string pkgRoot = GetCurrentPackageRootAssetPath();
            List<string> candidates = BuildPoolAssetCandidatePaths(relativeOrSubPath, pkgRoot);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (AssetExistsAtPath(candidates[i]))
                {
                    return candidates[i];
                }
            }

            string rel = ExtractPoolRelativeSubPath(relativeOrSubPath.Replace('\\', '/').Trim().TrimStart('/'));

            // Priority 3b: Project Assets/Samples/**/PoolAssets/<rel>
            string samplesHit = FindInAssetsSamplesPool(rel);
            if (!string.IsNullOrEmpty(samplesHit))
            {
                return samplesHit;
            }

            // Priority 4: Exact filename + extension fallback via AssetDatabase.FindAssets
            string fileName = Path.GetFileName(rel);
            string baseName = Path.GetFileNameWithoutExtension(rel);
            string expectedExt = Path.GetExtension(rel);
            if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(baseName))
            {
                return null;
            }

            var searchRoots = new List<string>(3);
            if (IsSearchableAssetRoot(pkgRoot)) AddUniquePath(searchRoots, pkgRoot);
            if (IsSearchableAssetRoot(DefaultPackageRoot)) AddUniquePath(searchRoots, DefaultPackageRoot);
            if (IsSearchableAssetRoot("Assets")) AddUniquePath(searchRoots, "Assets");

            if (searchRoots.Count == 0)
            {
                return null;
            }

            string[] guids = AssetDatabase.FindAssets(baseName, searchRoots.ToArray());
            if (guids == null || guids.Length == 0)
            {
                return null;
            }

            string relSuffix = "/" + rel;
            string bestPath = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < guids.Length; i++)
            {
                string candidatePath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrWhiteSpace(candidatePath)) continue;

                string normalizedCand = candidatePath.Replace('\\', '/');
                if (!string.Equals(Path.GetFileName(normalizedCand), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!string.Equals(Path.GetExtension(normalizedCand), expectedExt, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int score = 0;
                if (normalizedCand.EndsWith(relSuffix, StringComparison.OrdinalIgnoreCase)) score += 100;
                if (normalizedCand.IndexOf("/PoolAssets/", StringComparison.OrdinalIgnoreCase) >= 0) score += 40;
                if (normalizedCand.StartsWith(pkgRoot + "/", StringComparison.OrdinalIgnoreCase)) score += 20;
                else if (normalizedCand.StartsWith(DefaultPackageRoot + "/", StringComparison.OrdinalIgnoreCase)) score += 15;
                else if (normalizedCand.StartsWith(LegacyAssetsPoolRoot + "/", StringComparison.OrdinalIgnoreCase)) score += 10;

                if (bestPath == null ||
                    score > bestScore ||
                    (score == bestScore && string.Compare(normalizedCand, bestPath, StringComparison.OrdinalIgnoreCase) < 0))
                {
                    bestPath = normalizedCand;
                    bestScore = score;
                }
            }

            return bestPath;
        }

        private static string ExtractPoolRelativeSubPath(string normalized)
        {
            const string marker = "PoolAssets/";
            int idx = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                return normalized.Substring(idx + marker.Length).TrimStart('/');
            }
            return normalized;
        }

        private static void AddUniquePath(List<string> list, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
            list.Add(path);
        }

        private static bool AssetExistsAtPath(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath)) return false;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            if (!string.IsNullOrEmpty(guid)) return true;
            return AssetDatabase.LoadMainAssetAtPath(assetPath) != null;
        }

        private static bool IsSearchableAssetRoot(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;
            if (string.Equals(folderPath, "Assets", StringComparison.OrdinalIgnoreCase)) return true;
            return AssetDatabase.IsValidFolder(folderPath);
        }

        private static string FindInAssetsSamplesPool(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel) || string.IsNullOrWhiteSpace(Application.dataPath))
            {
                return null;
            }

            string samplesDir = Path.Combine(Application.dataPath, "Samples");
            if (!Directory.Exists(samplesDir))
            {
                return null;
            }

            string[] poolDirs = Directory.GetDirectories(samplesDir, "PoolAssets", SearchOption.AllDirectories);
            Array.Sort(poolDirs, StringComparer.OrdinalIgnoreCase);

            string relOs = rel.Replace('/', Path.DirectorySeparatorChar);
            string dataPathNorm = Application.dataPath.Replace('\\', '/').TrimEnd('/');

            for (int i = 0; i < poolDirs.Length; i++)
            {
                string fullCandidate = Path.Combine(poolDirs[i], relOs);
                if (!File.Exists(fullCandidate)) continue;

                string fullNorm = fullCandidate.Replace('\\', '/');
                if (fullNorm.StartsWith(dataPathNorm + "/", StringComparison.OrdinalIgnoreCase))
                {
                    string assetPath = "Assets/" + fullNorm.Substring(dataPathNorm.Length + 1);
                    if (AssetExistsAtPath(assetPath))
                    {
                        return assetPath;
                    }
                }
            }

            return null;
        }

        private static void RecordMissingPoolAsset(string kind, string relPath, string resolvedPath)
        {
            string entry = string.IsNullOrWhiteSpace(relPath) ? $"<{kind}:empty>" : relPath;
            if (_activeMissingPoolAssets != null && !_activeMissingPoolAssets.Contains(entry))
            {
                _activeMissingPoolAssets.Add(entry);
            }
            Debug.LogError(
                $"[VfxRecipeJsonCompiler] Missing required PoolAsset ({kind}): '{entry}' " +
                $"(resolvedPath='{resolvedPath ?? "<unresolved>"}', packageRoot='{GetCurrentPackageRootAssetPath()}').");
        }

        private static Texture2D LoadPoolTex(string relPath)
        {
            string resolved = ResolvePoolAssetPath(relPath);
            Texture2D tex = !string.IsNullOrEmpty(resolved)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(resolved)
                : null;
            if (tex == null)
            {
                RecordMissingPoolAsset("Texture2D", relPath, resolved);
            }
            return tex;
        }

        private static Mesh LoadPoolMesh(string relPath)
        {
            string resolved = ResolvePoolAssetPath(relPath);
            Mesh mesh = !string.IsNullOrEmpty(resolved)
                ? AssetDatabase.LoadAssetAtPath<Mesh>(resolved)
                : null;
            if (mesh == null)
            {
                RecordMissingPoolAsset("Mesh", relPath, resolved);
            }
            return mesh;
        }

        private static void FaceCamera(Transform t, Camera cam)
        {
            if (t == null || cam == null) return;
            Vector3 toCam = cam.transform.position - t.position;
            if (toCam.sqrMagnitude > 1e-6f)
            {
                t.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            }
        }

        private static VfxSubEffectModule FindModule(VfxRecipeAsset recipe, VfxModuleCategory cat)
        {
            if (recipe == null || recipe.modules == null) return null;
            for (int i = 0; i < recipe.modules.Count; i++)
                if (recipe.modules[i] != null && recipe.modules[i].category == cat) return recipe.modules[i];
            return null;
        }

        private static float FindModuleRadius(VfxRecipeAsset recipe, VfxMassRole? role, VfxModuleCategory? cat, float fallback)
        {
            if (recipe == null || recipe.modules == null) return fallback;
            float maxR = -1f;
            for (int i = 0; i < recipe.modules.Count; i++)
            {
                var m = recipe.modules[i];
                if (m == null) continue;
                if (role.HasValue && m.massRole != role.Value) continue;
                if (cat.HasValue && m.category != cat.Value) continue;
                maxR = Mathf.Max(maxR, m.nominalRadius);
            }
            return maxR > 0.01f ? maxR : fallback;
        }

        private static BoundedStyleProfile FindStyleProfileById(string styleId)
        {
            if (!AssetDatabase.IsValidFolder("Assets/VFXForge")) return null;
            var guids = AssetDatabase.FindAssets("t:BoundedStyleProfile", new[] { "Assets/VFXForge" });
            for (int i = 0; i < guids.Length; i++)
            {
                var p = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (p != null && string.Equals(p.profileId, styleId, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        private static VfxRecipeAsset FindRecipeById(string recipeId)
        {
            if (!AssetDatabase.IsValidFolder("Assets/VFXForge")) return null;
            var guids = AssetDatabase.FindAssets("t:VfxRecipeAsset", new[] { "Assets/VFXForge" });
            for (int i = 0; i < guids.Length; i++)
            {
                var r = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (r != null && string.Equals(r.recipeId, recipeId, StringComparison.OrdinalIgnoreCase)) return r;
            }
            return null;
        }

        private static VfxModuleCategory InferDefaultCategory(VfxCarrierType carrier, string moduleId)
        {
            string n = (moduleId ?? string.Empty).ToLowerInvariant();
            if (n.Contains("decal") || n.Contains("crater") || n.Contains("scorch") || n.Contains("circle"))
                return VfxModuleCategory.Ground_Decal_Overlay;
            if (n.Contains("flash") || n.Contains("core") || n.Contains("charge"))
                return VfxModuleCategory.Anticipation_FlashCore;
            switch (carrier)
            {
                case VfxCarrierType.Flipbook_6Way: return VfxModuleCategory.Fluid_Volume_6Way;
                case VfxCarrierType.Ribbon_Beam_Trail: return VfxModuleCategory.Ribbon_Trail_Arc;
                case VfxCarrierType.Decal_Particle_Swarm: return VfxModuleCategory.Debris_Embers_Swarm;
                default: return VfxModuleCategory.Mesh_Erosion_Scroll;
            }
        }

        private static bool TryParseParamEnum(string canonicalId, string rawStr, out int value)
        {
            value = 0;
            if (string.Equals(canonicalId, VfxParamId.BillboardMode, StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse(rawStr, true, out VfxBillboardMode bm))
            {
                value = (int)bm;
                return true;
            }
            if (string.Equals(canonicalId, VfxParamId.SurfaceKind, StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse(rawStr, true, out VfxSurfaceKind sk))
            {
                value = (int)sk;
                return true;
            }
            if (string.Equals(canonicalId, VfxParamId.QualityPreset, StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse(rawStr, true, out VfxQualityPreset qp))
            {
                value = (int)qp;
                return true;
            }
            if (string.Equals(canonicalId, VfxParamId.LodTier, StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse(rawStr, true, out VfxLodTier lt))
            {
                value = (int)lt;
                return true;
            }
            return false;
        }

        private static bool TryParseEnum<T>(string raw, out T value) where T : struct
        {
            value = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            return Enum.TryParse(raw.Trim(), false, out value);
        }

        private static string GetString(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out object v) ? v as string : null;

        private static bool TryGetBool(Dictionary<string, object> d, string key, out bool val)
        {
            val = false;
            if (d.TryGetValue(key, out object v) && v is bool b)
            {
                val = b;
                return true;
            }
            return false;
        }

        private static bool TryGetNumber(Dictionary<string, object> d, string key, out float val)
        {
            val = 0f;
            return d.TryGetValue(key, out object v) && TryConvertFloat(v, out val);
        }

        private static bool TryConvertFloat(object v, out float val)
        {
            val = 0f;
            if (v is double d) { val = (float)d; return true; }
            if (v is long l) { val = l; return true; }
            if (v is int i) { val = i; return true; }
            if (v is float f) { val = f; return true; }
            return false;
        }

        private static bool TryConvertVec3(object v, out Vector3 vec)
        {
            vec = Vector3.zero;
            if (v is List<object> list && list.Count == 3 &&
                TryConvertFloat(list[0], out float x) &&
                TryConvertFloat(list[1], out float y) &&
                TryConvertFloat(list[2], out float z))
            {
                vec = new Vector3(x, y, z);
                return true;
            }
            if (v is Dictionary<string, object> d &&
                TryGetNumber(d, "x", out float dx) &&
                TryGetNumber(d, "y", out float dy) &&
                TryGetNumber(d, "z", out float dz))
            {
                vec = new Vector3(dx, dy, dz);
                return true;
            }
            return false;
        }

        private static bool TryConvertColor(object v, float maxComponent, out Color col, out string error)
        {
            col = Color.white;
            error = string.Empty;
            float r, g, b, a = 1f;

            if (v is List<object> list && (list.Count == 3 || list.Count == 4))
            {
                if (!TryConvertFloat(list[0], out r) || !TryConvertFloat(list[1], out g) || !TryConvertFloat(list[2], out b))
                {
                    error = "Color array elements must be numbers.";
                    return false;
                }
                if (list.Count == 4 && !TryConvertFloat(list[3], out a))
                {
                    error = "Color array alpha must be a number.";
                    return false;
                }
            }
            else if (v is Dictionary<string, object> d)
            {
                if (!TryGetNumber(d, "r", out r) || !TryGetNumber(d, "g", out g) || !TryGetNumber(d, "b", out b))
                {
                    error = "Color object requires numeric r, g, b.";
                    return false;
                }
                if (d.ContainsKey("a") && !TryGetNumber(d, "a", out a))
                {
                    error = "Color object alpha must be numeric.";
                    return false;
                }
            }
            else
            {
                error = "Color must be [r,g,b(,a)] array or {r,g,b(,a)} object.";
                return false;
            }

            if (r < 0f || r > maxComponent || g < 0f || g > maxComponent || b < 0f || b > maxComponent || a < 0f || a > 1f)
            {
                error = $"Color components ({r:F2},{g:F2},{b:F2},{a:F2}) exceed allowed range [0..{maxComponent:F1}] / alpha [0..1].";
                return false;
            }
            col = new Color(r, g, b, a);
            return true;
        }

        private static List<object> ColorToList(Color c) =>
            new List<object> { c.r, c.g, c.b, c.a };

        private static Color NormalizeToLdr(Color hdr)
        {
            float m = Mathf.Max(1f, Mathf.Max(hdr.r, Mathf.Max(hdr.g, hdr.b)));
            return new Color(Mathf.Clamp01(hdr.r / m), Mathf.Clamp01(hdr.g / m), Mathf.Clamp01(hdr.b / m), 1f);
        }

        private static void AddError(VfxCompileResult result, string code, string field, string message)
        {
            result.issues.Add(new VfxCompileIssue
            {
                code = code,
                severity = "Error",
                field = field,
                message = message
            });
        }

        private static bool HasAnyError(VfxCompileResult result)
        {
            for (int i = 0; i < result.issues.Count; i++)
                if (result.issues[i].severity == "Error") return true;
            return false;
        }

        private static void AddBudgetCheck(VfxCompileResult result, string metric, string actual, string limit, bool passed)
        {
            result.budgetChecks.Add(new BudgetCheckItem
            {
                metric = metric,
                actual = actual,
                limit = limit,
                passed = passed
            });
        }

        private static string SerializeCompileResult(VfxCompileResult r)
        {
            var issuesOut = new List<object>();
            foreach (var iss in r.issues)
            {
                issuesOut.Add(new Dictionary<string, object>
                {
                    ["code"] = iss.code,
                    ["severity"] = iss.severity,
                    ["field"] = iss.field,
                    ["message"] = iss.message
                });
            }
            var checksOut = new List<object>();
            foreach (var chk in r.budgetChecks)
            {
                checksOut.Add(new Dictionary<string, object>
                {
                    ["metric"] = chk.metric,
                    ["actual"] = chk.actual,
                    ["limit"] = chk.limit,
                    ["passed"] = chk.passed
                });
            }
            var root = new Dictionary<string, object>
            {
                ["passed"] = r.passed,
                ["recipeId"] = r.recipeId,
                ["displayName"] = r.displayName,
                ["archetype"] = r.archetype,
                ["lifecycleMode"] = r.lifecycleMode,
                ["styleFamily"] = r.styleFamily,
                ["sourceJsonPath"] = r.sourceJsonPath,
                ["recipeAssetPath"] = r.recipeAssetPath ?? string.Empty,
                ["styleAssetPath"] = r.styleAssetPath ?? string.Empty,
                ["prefabAssetPath"] = r.prefabAssetPath ?? string.Empty,
                ["layer4Passed"] = r.layer4Passed,
                ["verifyExecuted"] = r.verifyExecuted,
                ["layer7Passed"] = r.layer7Passed,
                ["captureExecuted"] = r.captureExecuted,
                ["framesDirectory"] = r.framesDirectory ?? string.Empty,
                ["frameCount"] = r.frameCount,
                ["fps"] = r.fps,
                ["durationSeconds"] = r.durationSeconds,
                ["peakTriangles"] = r.peakTriangles,
                ["triangleLimit"] = r.triangleLimit,
                ["peakActiveParticles"] = r.peakActiveParticles,
                ["peakEstimatedBatches"] = r.peakEstimatedBatches,
                ["batchLimit"] = r.batchLimit,
                ["peakTextureVramMB"] = r.peakTextureVramMB,
                ["vramLimitMB"] = r.vramLimitMB,
                ["pinkMaterialCount"] = r.pinkMaterialCount,
                ["consoleErrorCount"] = r.consoleErrorCount,
                ["issues"] = issuesOut,
                ["budgetChecks"] = checksOut
            };
            return VfxMiniJson.Serialize(root, true);
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string GetForgeRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }

        private static string GetArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return string.Empty;
        }

        private static bool HasFlag(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
