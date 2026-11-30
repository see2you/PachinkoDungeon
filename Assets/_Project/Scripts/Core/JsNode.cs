using System;
using System.Collections.Generic;
using System.Text;

namespace PD.Core
{
    public enum JsKind
    {
        Undefined,
        Null,
        Bool,
        Number,
        String,
        Array,
        Object,
    }

    /// <summary>
    /// JSON 값 하나를 JS의 값처럼 다룬다 (<c>JSON.parse</c>가 낸 것). 저장 읽기(<c>loadSave</c>)처럼 모양을 믿을 수 없는 글을
    /// HTML과 같은 결과로 읽으려고 둔다: <c>Number(값)</c>, 참거짓, <c>String(값)</c>, <c>o[열쇠]</c>, <c>for (k in o)</c>를 JS와 같게.
    /// <para>
    /// 객체의 열쇠 차례는 JS와 같다 (<see cref="JsDict{T}"/>: 배열 번호 꼴은 작은 수부터, 나머지는 넣은 차례).
    /// 객체에 프로토타입은 없다: <c>constructor</c>, <c>toString</c>, <c>__proto__</c> 같은 열쇠는 HTML에서 JS의 프로토타입 때문에
    /// 다르게 되는 일이 있으나 게임이 쓰는 저장에는 나오지 않는다 (U3 기록의 가정).
    /// </para>
    /// UnityEngine과 Json.NET을 쓰지 않는다 (PD.Core).
    /// </summary>
    public sealed class JsNode
    {
        public static readonly JsNode Undefined = new JsNode(JsKind.Undefined);
        public static readonly JsNode Null = new JsNode(JsKind.Null);
        public static readonly JsNode True = new JsNode(JsKind.Bool) { _bool = true };
        public static readonly JsNode False = new JsNode(JsKind.Bool);

        public readonly JsKind Kind;
        bool _bool;
        double _num;
        string _str;
        List<JsNode> _arr;
        JsDict<JsNode> _obj;

        JsNode(JsKind kind)
        {
            Kind = kind;
        }

        public static JsNode Bool(bool b)
        {
            return b ? True : False;
        }

        public static JsNode Num(double x)
        {
            return new JsNode(JsKind.Number) { _num = x };
        }

        public static JsNode Str(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            return new JsNode(JsKind.String) { _str = s };
        }

        public static JsNode NewArray()
        {
            return new JsNode(JsKind.Array) { _arr = new List<JsNode>() };
        }

        public static JsNode NewObject()
        {
            return new JsNode(JsKind.Object) { _obj = new JsDict<JsNode>() };
        }

        public bool IsUndefined
        {
            get { return Kind == JsKind.Undefined; }
        }

        public bool IsNull
        {
            get { return Kind == JsKind.Null; }
        }

        public bool IsBool
        {
            get { return Kind == JsKind.Bool; }
        }

        public bool IsNumber
        {
            get { return Kind == JsKind.Number; }
        }

        public bool IsString
        {
            get { return Kind == JsKind.String; }
        }

        public bool IsArray
        {
            get { return Kind == JsKind.Array; }
        }

        public bool IsObject
        {
            get { return Kind == JsKind.Object; }
        }

        /// <summary>JS의 <c>typeof v === 'object' &amp;&amp; v !== null</c> (객체와 배열).</summary>
        public bool IsObjectLike
        {
            get { return Kind == JsKind.Object || Kind == JsKind.Array; }
        }

        /// <summary>참거짓 값 (Bool일 때만).</summary>
        public bool BoolValue
        {
            get { return _bool; }
        }

        /// <summary>수 (Number일 때만).</summary>
        public double NumberValue
        {
            get { return _num; }
        }

        /// <summary>글 (String일 때만, 아니면 null).</summary>
        public string StringValue
        {
            get { return _str; }
        }

        /// <summary>배열의 값들 (Array일 때만, 아니면 null).</summary>
        public List<JsNode> Items
        {
            get { return _arr; }
        }

        /// <summary>객체의 칸들 (Object일 때만, 아니면 null).</summary>
        public JsDict<JsNode> Props
        {
            get { return _obj; }
        }

        /// <summary>객체에 칸을 넣는다 (<c>o[k] = v</c>. 이미 있으면 자리는 그대로, 값만 바꾼다).</summary>
        public void Set(string key, JsNode value)
        {
            if (_obj == null) throw new InvalidOperationException("객체가 아니다: " + Kind);
            _obj[key] = value ?? Undefined;
        }

        /// <summary>배열 끝에 넣는다 (<c>a.push(v)</c>).</summary>
        public void Add(JsNode value)
        {
            if (_arr == null) throw new InvalidOperationException("배열이 아니다: " + Kind);
            _arr.Add(value ?? Undefined);
        }

        /// <summary>
        /// JS의 <c>v[key]</c>. 객체는 그 칸(없으면 undefined), 배열과 글은 번호와 <c>length</c>, 수와 참거짓은 undefined.
        /// undefined와 null에서 읽으면 JS처럼 멈춘다 (TypeError).
        /// </summary>
        public JsNode Get(string key)
        {
            switch (Kind)
            {
                case JsKind.Object:
                {
                    JsNode v;
                    return _obj.TryGetValue(key, out v) ? v : Undefined;
                }
                case JsKind.Array:
                {
                    uint i;
                    if (JsDict<JsNode>.IsArrayIndex(key, out i)) return i < _arr.Count ? _arr[(int)i] : Undefined;
                    return key == "length" ? Num(_arr.Count) : Undefined;
                }
                case JsKind.String:
                {
                    uint i;
                    if (JsDict<JsNode>.IsArrayIndex(key, out i)) return i < _str.Length ? Str(_str[(int)i].ToString()) : Undefined;
                    return key == "length" ? Num(_str.Length) : Undefined;
                }
                case JsKind.Undefined:
                case JsKind.Null:
                    throw new InvalidOperationException("TypeError: " + (Kind == JsKind.Null ? "null" : "undefined") + "에서 '" + key + "'를 읽었다");
                default:
                    return Undefined;
            }
        }

        /// <summary>JS의 참거짓: undefined, null, false, 0, -0, NaN, 빈 글이 거짓. 객체와 배열은 늘 참.</summary>
        public bool Truthy()
        {
            switch (Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return _bool;
                case JsKind.Number: return _num != 0 && !double.IsNaN(_num);
                case JsKind.String: return _str.Length > 0;
                default: return true;
            }
        }

        /// <summary>
        /// JS의 <c>Number(v)</c>: undefined는 NaN, null은 0, 참거짓은 1·0, 글은 <see cref="JsNum.Parse"/>,
        /// 배열은 <c>String(배열)</c>을 수로 (<c>[]</c>는 0, <c>[5]</c>는 5), 객체는 NaN.
        /// 비교 <c>v &gt;= 1</c>처럼 한쪽이 수인 비교도 이 값으로 한다.
        /// </summary>
        public double ToNumber()
        {
            switch (Kind)
            {
                case JsKind.Undefined: return double.NaN;
                case JsKind.Null: return 0;
                case JsKind.Bool: return _bool ? 1 : 0;
                case JsKind.Number: return _num;
                case JsKind.String: return JsNum.Parse(_str);
                case JsKind.Array: return JsNum.Parse(ToJsString());
                default: return double.NaN;
            }
        }

        /// <summary>JS의 <c>String(v)</c>. 객체의 열쇠로 쓸 때(<c>o[v]</c>)의 글자와 같다. 배열은 <c>join(',')</c> (null과 undefined는 빈 글).</summary>
        public string ToJsString()
        {
            switch (Kind)
            {
                case JsKind.Undefined: return "undefined";
                case JsKind.Null: return "null";
                case JsKind.Bool: return _bool ? "true" : "false";
                case JsKind.Number: return JsNum.ToString(_num);
                case JsKind.String: return _str;
                case JsKind.Array:
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < _arr.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        JsNode x = _arr[i];
                        if (x.Kind == JsKind.Undefined || x.Kind == JsKind.Null) continue;
                        sb.Append(x.ToJsString());
                    }
                    return sb.ToString();
                }
                default: return "[object Object]";
            }
        }

        /// <summary>
        /// JS의 <c>for (const k in v)</c>가 도는 열쇠들: 객체는 칸의 차례, 배열과 글은 "0"부터의 번호, 그 밖(수, 참거짓, undefined, null)은 없음.
        /// </summary>
        public List<string> ForInKeys()
        {
            switch (Kind)
            {
                case JsKind.Object: return _obj.Keys();
                case JsKind.Array: return Indices(_arr.Count);
                case JsKind.String: return Indices(_str.Length);
                default: return new List<string>();
            }
        }

        static List<string> Indices(int n)
        {
            var list = new List<string>(n);
            for (int i = 0; i < n; i++) list.Add(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return list;
        }

        /// <summary>
        /// <c>JSON.parse(JSON.stringify(v))</c>로 베낀 것: 객체와 배열은 새로 만들고, -0은 0이 되고, NaN과 무한은 null이 되며,
        /// 객체의 undefined 칸은 빠지고 배열의 undefined는 null이 된다.
        /// </summary>
        public JsNode JsonClone()
        {
            switch (Kind)
            {
                case JsKind.Number:
                    if (double.IsNaN(_num) || double.IsInfinity(_num)) return Null;
                    return _num == 0 ? Num(0) : Num(_num);
                case JsKind.String: return Str(_str);
                case JsKind.Array:
                {
                    var a = NewArray();
                    foreach (JsNode x in _arr) a.Add(x.Kind == JsKind.Undefined ? Null : x.JsonClone());
                    return a;
                }
                case JsKind.Object:
                {
                    var o = NewObject();
                    foreach (string k in _obj.Keys())
                    {
                        JsNode x = _obj[k];
                        if (x.Kind == JsKind.Undefined) continue;
                        o.Set(k, x.JsonClone());
                    }
                    return o;
                }
                default: return this;
            }
        }

        public override string ToString()
        {
            return JsJson.Stringify(this) ?? "undefined";
        }
    }
}
