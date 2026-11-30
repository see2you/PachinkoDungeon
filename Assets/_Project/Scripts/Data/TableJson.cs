using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PD.Core;

namespace PD.Data
{
    /// <summary>
    /// 표 하나(JSON 글)를 읽는다. HTML의 <c>JSON.parse</c>와 같은 값이 나오게 직접 읽는다 (결과는 Json.NET의 JToken).
    /// <list type="bullet">
    /// <item>수는 JS의 number(double)와 비트까지 같다. 글을 수로 바꾸는 일은 <see cref="JsNum.Parse"/>가 정확히 한다.
    /// Json.NET의 읽기는 런타임의 <c>double.Parse</c>를 부르는데, 유니티의 Mono·IL2CPP에서는 이것이 마지막 비트를 틀리게 읽는 소수가 있다
    /// (2026-11-30: 표 <c>stage</c>, <c>dgn_gold</c>, <c>dgn_equip</c>의 14개). 그래서 Json.NET은 결과를 담는 그릇(JToken)으로만 쓴다.</item>
    /// <item>점과 지수가 없는 수는 long에 들면 정수(<see cref="JTokenType.Integer"/>), 아니면 double이다. <c>-0</c>은 JS처럼 -0(double)이다.</item>
    /// <item>날짜처럼 보이는 글을 날짜로 바꾸지 않는다 (JS는 글 그대로 둔다).</item>
    /// <item>같은 열쇠가 두 번 나오면 뒤의 것 (JS와 같다).</item>
    /// <item>JSON.parse처럼 엄격하다: 주석, 끝의 쉼표, 작은따옴표, 글 뒤에 남은 것은 틀린 글이다.</item>
    /// </list>
    /// </summary>
    public static class TableJson
    {
        const int MaxDepth = 256;

        public static JToken Parse(string json)
        {
            var p = new Reader(json);
            p.Space();
            JToken v = p.Value(0);
            p.Space();
            if (p.Pos != json.Length) throw p.Fail("JSON 뒤에 다른 글이 있다");
            return v;
        }

        sealed class Reader
        {
            readonly string _s;
            public int Pos;

            public Reader(string s)
            {
                _s = s ?? "";
            }

            public JsonReaderException Fail(string what)
            {
                return new JsonReaderException(what + " (" + Pos + "번째 글자)");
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

            public JToken Value(int depth)
            {
                if (depth > MaxDepth) throw Fail("너무 깊다");
                if (Pos >= _s.Length) throw Fail("값이 없다");
                char c = _s[Pos];
                switch (c)
                {
                    case '{': return Obj(depth);
                    case '[': return Arr(depth);
                    case '"': return new JValue(Str());
                    case 't':
                        Word("true");
                        return new JValue(true);
                    case 'f':
                        Word("false");
                        return new JValue(false);
                    case 'n':
                        Word("null");
                        return JValue.CreateNull();
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Num();
                        throw Fail("값이 올 자리에 '" + c + "'");
                }
            }

            void Word(string w)
            {
                if (string.CompareOrdinal(_s, Pos, w, 0, w.Length) != 0 || Pos + w.Length > _s.Length) throw Fail(w + "가 아니다");
                Pos += w.Length;
            }

            JObject Obj(int depth)
            {
                var o = new JObject();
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
                    o[key] = Value(depth + 1);    // 같은 열쇠면 뒤의 것 (자리는 앞의 것)
                    Space();
                    if (Pos >= _s.Length) throw Fail("'}'가 없다");
                    char c = _s[Pos++];
                    if (c == '}') return o;
                    if (c != ',') throw Fail("',' 또는 '}'가 와야 한다");
                }
            }

            JArray Arr(int depth)
            {
                var a = new JArray();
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
            JToken Num()
            {
                int start = Pos;
                bool neg = false;
                if (_s[Pos] == '-')
                {
                    neg = true;
                    Pos++;
                }
                if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("수가 아니다");
                if (_s[Pos] == '0') Pos++;
                else
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                bool isInt = true;
                if (Pos < _s.Length && _s[Pos] == '.')
                {
                    isInt = false;
                    Pos++;
                    if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("점 뒤에 자릿수가 없다");
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                }
                if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    isInt = false;
                    Pos++;
                    if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-')) Pos++;
                    if (Pos >= _s.Length || !Digit(_s[Pos])) throw Fail("지수에 자릿수가 없다");
                    while (Pos < _s.Length && Digit(_s[Pos])) Pos++;
                }
                string text = _s.Substring(start, Pos - start);
                if (isInt)
                {
                    int ds = neg ? 1 : 0, n = text.Length - ds;
                    if (n <= 18 && !(neg && n == 1 && text[1] == '0'))   // 18자리까지는 long에 든다. -0은 JS처럼 double -0
                    {
                        long v = 0;
                        for (int k = ds; k < text.Length; k++) v = v * 10 + (text[k] - '0');
                        return new JValue(neg ? -v : v);
                    }
                }
                // new JValue(double)은 -0을 +0으로 바꾼다 (Json.NET이 0을 미리 만든 상자로 돌려준다). 상자를 직접 만들어 넘긴다.
                object boxed = JsNum.Parse(text);
                return new JValue(boxed);
            }

            static bool Digit(char c)
            {
                return c >= '0' && c <= '9';
            }
        }
    }
}
