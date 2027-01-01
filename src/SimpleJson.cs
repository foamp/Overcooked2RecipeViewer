using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OC2CustomOrderMod.Config
{
    /// <summary>
    /// 轻量、零依赖的 UTF-8 JSON 编解码器（严格兼容 .NET 3.5 Mono 与 .NET 8 单元测试）。
    /// 支持 object (Dictionary&lt;string, object&gt;)、array (List&lt;object&gt;)、string、double/long、bool、null。
    /// </summary>
    public static class SimpleJson
    {
        public static object Parse(string json)
        {
            if (json == null)
                throw new ArgumentNullException("json");
            Parser parser = new Parser(json);
            object value = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.IsEnd)
                throw new FormatException("Unexpected trailing characters in JSON at index " + parser.Index);
            return value;
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            object val = Parse(json);
            Dictionary<string, object> dict = val as Dictionary<string, object>;
            if (dict == null)
                throw new FormatException("Expected JSON object at root.");
            return dict;
        }

        public static string Serialize(object value, bool pretty = false)
        {
            StringBuilder sb = new StringBuilder(256);
            WriteValue(sb, value, pretty, 0);
            return sb.ToString();
        }

        private static void WriteIndent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++)
                sb.Append("  ");
        }

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int depth)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            string s = value as string;
            if (s != null)
            {
                WriteString(sb, s);
                return;
            }

            if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
                return;
            }

            if (value is int || value is long || value is short || value is byte || value is uint || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            if (value is float)
            {
                float f = (float)value;
                if (float.IsNaN(f) || float.IsInfinity(f))
                    sb.Append("0");
                else
                    sb.Append(f.ToString("0.####", CultureInfo.InvariantCulture));
                return;
            }

            if (value is double)
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d))
                    sb.Append("0");
                else
                    sb.Append(d.ToString("0.######", CultureInfo.InvariantCulture));
                return;
            }

            IDictionary<string, object> dict = value as IDictionary<string, object>;
            if (dict != null)
            {
                sb.Append('{');
                if (dict.Count > 0)
                {
                    bool first = true;
                    foreach (KeyValuePair<string, object> kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        if (pretty)
                        {
                            sb.Append('\n');
                            WriteIndent(sb, depth + 1);
                        }
                        WriteString(sb, kv.Key ?? string.Empty);
                        sb.Append(pretty ? ": " : ":");
                        WriteValue(sb, kv.Value, pretty, depth + 1);
                    }
                    if (pretty)
                    {
                        sb.Append('\n');
                        WriteIndent(sb, depth);
                    }
                }
                sb.Append('}');
                return;
            }

            System.Collections.IList list = value as System.Collections.IList;
            if (list != null)
            {
                sb.Append('[');
                if (list.Count > 0)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        if (pretty)
                        {
                            sb.Append('\n');
                            WriteIndent(sb, depth + 1);
                        }
                        WriteValue(sb, list[i], pretty, depth + 1);
                    }
                    if (pretty)
                    {
                        sb.Append('\n');
                        WriteIndent(sb, depth);
                    }
                }
                sb.Append(']');
                return;
            }

            WriteString(sb, value.ToString());
        }

        private static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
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
                            // 直接保留 UTF-8 中文字符，提升配置文件可读性
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        public static string GetString(Dictionary<string, object> dict, string key, string fallback = "")
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return fallback;
            return Convert.ToString(dict[key], CultureInfo.InvariantCulture);
        }

        public static bool GetBool(Dictionary<string, object> dict, string key, bool fallback = false)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return fallback;
            object v = dict[key];
            if (v is bool) return (bool)v;
            bool parsed;
            if (bool.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out parsed))
                return parsed;
            return fallback;
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int fallback = 0)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return fallback;
            object v = dict[key];
            if (v is int) return (int)v;
            if (v is long) return (int)(long)v;
            if (v is double) return (int)Math.Round((double)v);
            int parsed;
            if (int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        public static float GetFloat(Dictionary<string, object> dict, string key, float fallback = 0f)
        {
            if (dict == null || !dict.ContainsKey(key) || dict[key] == null)
                return fallback;
            object v = dict[key];
            if (v is float) return (float)v;
            if (v is double) return (float)(double)v;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            float parsed;
            if (float.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        public static Dictionary<string, object> GetObject(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key))
                return null;
            return dict[key] as Dictionary<string, object>;
        }

        public static List<object> GetArray(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key))
                return null;
            return dict[key] as List<object>;
        }

        private sealed class Parser
        {
            private readonly string _s;
            public int Index;

            public Parser(string s)
            {
                _s = s;
                Index = 0;
                // 跳过 UTF-8 BOM
                if (_s.Length > 0 && _s[0] == '\uFEFF')
                    Index = 1;
            }

            public bool IsEnd
            {
                get { return Index >= _s.Length; }
            }

            public void SkipWhitespace()
            {
                while (Index < _s.Length)
                {
                    char c = _s[Index];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                        Index++;
                    else
                        break;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (IsEnd)
                    throw new FormatException("Unexpected end of JSON input.");

                char c = _s[Index];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') return ParseLiteral("true", true);
                if (c == 'f') return ParseLiteral("false", false);
                if (c == 'n') return ParseLiteral("null", null);
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();

                throw new FormatException("Unexpected character '" + c + "' at index " + Index);
            }

            private Dictionary<string, object> ParseObject()
            {
                Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.Ordinal);
                Index++; // '{'
                SkipWhitespace();
                if (!IsEnd && _s[Index] == '}')
                {
                    Index++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (IsEnd || _s[Index] != '"')
                        throw new FormatException("Expected string key in object at index " + Index);
                    string key = ParseString();
                    SkipWhitespace();
                    if (IsEnd || _s[Index] != ':')
                        throw new FormatException("Expected ':' after key at index " + Index);
                    Index++;
                    object val = ParseValue();
                    dict[key] = val;
                    SkipWhitespace();
                    if (IsEnd)
                        throw new FormatException("Unterminated JSON object.");
                    if (_s[Index] == '}')
                    {
                        Index++;
                        return dict;
                    }
                    if (_s[Index] != ',')
                        throw new FormatException("Expected ',' or '}' in object at index " + Index);
                    Index++;
                }
            }

            private List<object> ParseArray()
            {
                List<object> list = new List<object>();
                Index++; // '['
                SkipWhitespace();
                if (!IsEnd && _s[Index] == ']')
                {
                    Index++;
                    return list;
                }

                while (true)
                {
                    object val = ParseValue();
                    list.Add(val);
                    SkipWhitespace();
                    if (IsEnd)
                        throw new FormatException("Unterminated JSON array.");
                    if (_s[Index] == ']')
                    {
                        Index++;
                        return list;
                    }
                    if (_s[Index] != ',')
                        throw new FormatException("Expected ',' or ']' in array at index " + Index);
                    Index++;
                }
            }

            private string ParseString()
            {
                Index++; // '"'
                StringBuilder sb = new StringBuilder();
                while (!IsEnd)
                {
                    char c = _s[Index++];
                    if (c == '"')
                        return sb.ToString();
                    if (c == '\\')
                    {
                        if (IsEnd)
                            throw new FormatException("Unterminated escape sequence in string.");
                        char esc = _s[Index++];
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
                                if (Index + 4 > _s.Length)
                                    throw new FormatException("Invalid unicode escape sequence.");
                                string hex = _s.Substring(Index, 4);
                                int code;
                                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    throw new FormatException("Invalid unicode hex '" + hex + "'.");
                                sb.Append((char)code);
                                Index += 4;
                                break;
                            default:
                                throw new FormatException("Invalid escape character '\\" + esc + "'.");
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
                if (Index + literal.Length <= _s.Length && string.CompareOrdinal(_s, Index, literal, 0, literal.Length) == 0)
                {
                    Index += literal.Length;
                    return value;
                }
                throw new FormatException("Expected '" + literal + "' at index " + Index);
            }

            private object ParseNumber()
            {
                int start = Index;
                if (_s[Index] == '-') Index++;
                bool isFloat = false;
                while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                if (!IsEnd && _s[Index] == '.')
                {
                    isFloat = true;
                    Index++;
                    while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                }
                if (!IsEnd && (_s[Index] == 'e' || _s[Index] == 'E'))
                {
                    isFloat = true;
                    Index++;
                    if (!IsEnd && (_s[Index] == '+' || _s[Index] == '-')) Index++;
                    while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                }

                string token = _s.Substring(start, Index - start);
                if (!isFloat)
                {
                    long lval;
                    if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out lval))
                    {
                        if (lval >= int.MinValue && lval <= int.MaxValue)
                            return (int)lval;
                        return lval;
                    }
                }
                double dval;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out dval))
                    return dval;
                throw new FormatException("Invalid number '" + token + "' at index " + start);
            }
        }
    }
}
