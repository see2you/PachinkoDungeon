using System;
using System.Text;

namespace PD.Core
{
    /// <summary>JSON 글이 틀렸을 때 (JS의 <c>JSON.parse</c>가 SyntaxError를 내는 곳).</summary>
    public sealed class JsJsonException : FormatException
    {
        public JsJsonException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// JS의 <c>JSON.parse</c>와 <c>JSON.stringify</c>를 <see cref="JsNode"/>로. 저장 파일을 HTML과 같은 글자로 읽고 쓰려고 둔다.
    /// <list type="bullet">
    /// <item>읽기는 JSON.parse처럼 엄격하다: 빈칸은 스페이스·탭·줄바꿈 둘뿐, 주석·끝의 쉼표·작은따옴표·글 뒤에 남은 것은 틀린 글이다.
    /// 수는 <see cref="JsNum.Parse"/>로 JS의 number와 비트까지 같게 읽는다 (<c>-0</c>은 -0, <c>1e400</c>은 무한). 같은 열쇠가 두 번 나오면 뒤의 값, 자리는 앞.</item>
    /// <item>쓰기는 JSON.stringify(빈칸 없음)와 한 글자도 같다: 열쇠는 JS 객체의 차례, 수는 <c>String(수)</c>(NaN과 무한은 null, -0은 0),
    /// 글은 <c>"</c>, <c>\</c>, 제어 문자(<c>\b \t \n \f \r</c>, 나머지는 <c>\u00xx</c>)와 짝이 없는 서로게이트(<c>\udxxx</c>)만 바꾸고 나머지는 그대로 둔다.
    /// 객체의 undefined 칸은 빠지고, 배열의 undefined는 null이다.</item>
    /// </list>
    /// </summary>
    public static class JsJson
    {
        const int MaxDepth = 2000;

        /// <summary>JSON.parse. 틀린 글이면 <see cref="JsJsonException"/>.</summary>
        public static JsNode Parse(string json)
        {
            if (json == null) throw new JsJsonException("글이 없다");
            var p = new Reader(json);
            p.Space();
            JsNode v = p.Value(0);
            p.Space();
            if (p.Pos != json.Length) throw p.Fail("JSON 뒤에 다른 글이 있다");
            return v;
        }

        /// <summary>JSON.parse를 <c>try</c>로 감싼 것. 틀린 글이면 거짓.</summary>
        public static bool TryParse(string json, out JsNode value)
        {
            try
            {
                value = Parse(json);
                return true;
            }
            catch (JsJsonException)
            {
                value = null;
                return false;
            }
        }

        /// <summary>JSON.stringify(v). 맨 위가 undefined면 null (JS도 글이 아닌 undefined를 낸다).</summary>
        public static string Stringify(JsNode v)
        {
            if (v == null || v.IsUndefined) return null;
            var sb = new StringBuilder();
            Write(sb, v);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, JsNode v)
        {
            switch (v.Kind)
            {
                case JsKind.Null:
                case JsKind.Undefined:
                    sb.Append("null");
                    return;
                case JsKind.Bool:
                    sb.Append(v.BoolValue ? "true" : "false");
                    return;
                case JsKind.Number:
                    WriteNumber(sb, v.NumberValue);
                    return;
                case JsKind.String:
                    Quote(sb, v.StringValue);
                    return;
                case JsKind.Array:
                {
                    sb.Append('[');
                    var items = v.Items;
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, items[i]);
                    }
                    sb.Append(']');
                    return;
                }
                default:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (string k in v.Props.Keys())
                    {
                        JsNode x = v.Props[k];
                        if (x.IsUndefined) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        Quote(sb, k);
                        sb.Append(':');
                        Write(sb, x);
                    }
                    sb.Append('}');
                    return;
                }
            }
        }

        /// <summary>JSON.stringify의 수: 끝이 있는 수는 <c>String(수)</c>, NaN과 무한은 null.</summary>
        public static void WriteNumber(StringBuilder sb, double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) sb.Append("null");
            else sb.Append(JsNum.ToString(x));
        }

        /// <summary>JSON.stringify의 글 (ECMAScript QuoteJSONString, 짝이 없는 서로게이트는 \udxxx).</summary>
        public static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\b': sb.Append("\\b"); continue;
                    case '\t': sb.Append("\\t"); continue;
                    case '\n': sb.Append("\\n"); continue;
                    case '\f': sb.Append("\\f"); continue;
                    case '\r': sb.Append("\\r"); continue;
                    case '"': sb.Append("\\\""); continue;
                    case '\\': sb.Append("\\\\"); continue;
                }
                if (c < 0x20)
                {
                    Hex4(sb, c);
                    continue;
                }
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    {
                        sb.Append(c);
                        sb.Append(s[++i]);
                    }
                    else Hex4(sb, c);
                    continue;
                }
                if (char.IsLowSurrogate(c))
                {
                    Hex4(sb, c);
                    continue;
                }
                sb.Append(c);
            }
            sb.Append('"');
        }

        static void Hex4(StringBuilder sb, char c)
        {
            const string hex = "0123456789abcdef";
            sb.Append("\\u");
            sb.Append(hex[(c >> 12) & 15]);
            sb.Append(hex[(c >> 8) & 15]);
            sb.Append(hex[(c >> 4) & 15]);
            sb.Append(hex[c & 15]);
        }

        sealed class Reader
        {
            readonly string _s;
            public int Pos;

            public Reader(string s)
            {
                _s = s;
            }

            public JsJsonException Fail(string what)
            {
                return new JsJsonException(what + " (" + Pos + "번째 글자)");
            }

            public void Space()
            {
                while (Pos < _s.Length)
                {
                    char c = _s[Pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') Pos++;
                    else break;
                }
            }

            public JsNode Value(int depth)
            {
                if (depth > MaxDepth) throw Fail("너무 깊다");
                if (Pos >= _s.Length) throw Fail("값이 없다");
                char c = _s[Pos];
                switch (c)
                {
                    case '{': return Obj(depth);
                    case '[': return Arr(depth);
                    case '"': return JsNode.Str(Str());
                    case 't':
                        Word("true");
                        return JsNode.True;
                    case 'f':
                        Word("false");
                        return JsNode.False;
                    case 'n':
                        Word("null");
                        return JsNode.Null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Num();
                        throw Fail("값이 올 자리에 '" + c + "'");
                }
            }

            void Word(string w)
            {
                if (Pos + w.Length > _s.Length || string.CompareOrdinal(_s, Pos, w, 0, w.Length) != 0) throw Fail(w + "가 아니다");
                Pos += w.Length;
            }

            JsNode Obj(int depth)
            {
                var o = JsNode.NewObject();
                Pos++;
                Space();
                if (Pos < _s.Length && _s[Pos] == '}')
                {
                    Pos++;
                    return o;
                }
                while (true)
                {
                    Space();
                    if (Pos >= _s.Length || _s[Pos] != '"') throw Fail("열쇠가 와야 한다");
                    string key = Str();
                    Space();
                    if (Pos >= _s.Length || _s[Pos] != ':') throw Fail("':'가 와야 한다");
                    Pos++;
                    Space();
                    o.Set(key, Value(depth + 1));   // 같은 열쇠면 뒤의 값 (자리는 앞의 것)
                    Space();
                    if (Pos >= _s.Length) throw Fail("'}'가 없다");
                    char c = _s[Pos++];
                    if (c == '}') return o;
                    if (c != ',') throw Fail("',' 또는 '}'가 와야 한다");
                }
            }

            JsNode Arr(int depth)
            {
                var a = JsNode.NewArray();
                Pos++;
                Space();
                if (Pos < _s.Length && _s[Pos] == ']')
                {
                    Pos++;
                    return a;
                }
                while (true)
                {
                    Space();
                    a.Add(Value(depth + 1));
                    Space();
                    if (Pos >= _s.Length) throw Fail("']'가 없다");
                    char c = _s[Pos++];
                    if (c == ']') return a;
                    if (c != ',') throw Fail("',' 또는 ']'가 와야 한다");
                }
            }

            string Str()
            {
                Pos++;   // "
                var sb = new StringBuilder();
                while (true)
                {
                    if (Pos >= _s.Length) throw Fail("글이 닫히지 않았다");
                    char c = _s[Pos++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) throw Fail("글 안에 제어 문자");
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (Pos >= _s.Length) throw Fail("글이 닫히지 않았다");
                    char e = _s[Pos++];
                    switch (e)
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
                        {
                            if (Pos + 4 > _s.Length) throw Fail("\\u 뒤에 네 자리가 없다");
                            int v = 0;
                            for (int k = 0; k < 4; k++)
                            {
                                char h = _s[Pos++];
                                int d = h >= '0' && h <= '9' ? h - '0' : h >= 'a' && h <= 'f' ? h - 'a' + 10 : h >= 'A' && h <= 'F' ? h - 'A' + 10 : -1;
                                if (d < 0) throw Fail("\\u 뒤가 16진수가 아니다");
                                v = v * 16 + d;
                            }
                            sb.Append((char)v);
                            break;
                        }
                        default: throw Fail("모르는 \\" + e);
                    }
                }
            }

            // JSON의 수: -?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?
            JsNode Num()
            {
                int start = Pos;
                if (_s[Pos] == '-') Pos++;
                if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("수가 아니다");
                if (_s[Pos] == '0') Pos++;
                else
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                if (Pos < _s.Length && _s[Pos] == '.')
                {
                    Pos++;
                    if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("점 뒤에 자릿수가 없다");
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                }
                if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    Pos++;
                    if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-')) Pos++;
                    if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("지수에 자릿수가 없다");
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                }
                return JsNode.Num(JsNum.Parse(_s.Substring(start, Pos - start)));
            }

            static bool Digit(char c)
            {
                return c >= '0' && c <= '9';
            }
        }
    }
}
