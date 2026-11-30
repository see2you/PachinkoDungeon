namespace PD.Core
{
    /// <summary>
    /// JS의 연산자를 <see cref="JsNode"/>에 (표의 검사처럼 값의 꼴을 믿을 수 없는 곳에서 HTML과 같은 결과를 내려고).
    /// 객체와 배열은 먼저 원시 값으로 바꾼다(ToPrimitive: <c>String(값)</c>). 값을 바꾸는 부작용은 없다.
    /// </summary>
    public static class JsOps
    {
        /// <summary>ToPrimitive: 객체와 배열은 그 글(<c>[object Object]</c>, <c>join(',')</c>), 나머지는 그대로.</summary>
        public static JsNode Prim(JsNode v)
        {
            return v.IsObjectLike ? JsNode.Str(v.ToJsString()) : v;
        }

        /// <summary>JS <c>a + b</c>: 한쪽이라도 글이면 이어 붙이고, 아니면 수로 더한다.</summary>
        public static JsNode Add(JsNode a, JsNode b)
        {
            JsNode pa = Prim(a), pb = Prim(b);
            if (pa.IsString || pb.IsString) return JsNode.Str(pa.ToJsString() + pb.ToJsString());
            return JsNode.Num(pa.ToNumber() + pb.ToNumber());
        }

        /// <summary>JS <c>a &lt; b</c>: 둘 다 글이면 UTF-16 차례로, 아니면 수로 (NaN이 있으면 거짓).</summary>
        public static bool Lt(JsNode a, JsNode b)
        {
            JsNode pa = Prim(a), pb = Prim(b);
            if (pa.IsString && pb.IsString) return string.CompareOrdinal(pa.StringValue, pb.StringValue) < 0;
            return pa.ToNumber() < pb.ToNumber();
        }

        /// <summary>JS <c>a &gt; b</c>.</summary>
        public static bool Gt(JsNode a, JsNode b)
        {
            return Lt(b, a);
        }

        /// <summary>JS <c>a &gt;= b</c>: 둘 다 글이면 UTF-16 차례로, 아니면 수로 (NaN이 있으면 거짓).</summary>
        public static bool Ge(JsNode a, JsNode b)
        {
            JsNode pa = Prim(a), pb = Prim(b);
            if (pa.IsString && pb.IsString) return string.CompareOrdinal(pa.StringValue, pb.StringValue) >= 0;
            return pa.ToNumber() >= pb.ToNumber();
        }

        /// <summary>JS <c>a &gt; 수</c> (한쪽이 수면 다른 쪽도 수로 바꾼다).</summary>
        public static bool Gt(JsNode a, double b)
        {
            return a.ToNumber() > b;
        }

        /// <summary>JS <c>a &gt;= 수</c>.</summary>
        public static bool Ge(JsNode a, double b)
        {
            return a.ToNumber() >= b;
        }

        /// <summary>JS <c>a &lt; 수</c>.</summary>
        public static bool Lt(JsNode a, double b)
        {
            return a.ToNumber() < b;
        }

        /// <summary>JS <c>a === b</c>: 꼴이 같고 값이 같다 (수는 NaN이 같지 않고 +0과 -0은 같다, 객체와 배열은 같은 것일 때만).</summary>
        public static bool StrictEquals(JsNode a, JsNode b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return true;
                case JsKind.Bool: return a.BoolValue == b.BoolValue;
                case JsKind.Number: return a.NumberValue == b.NumberValue;
                case JsKind.String: return string.CompareOrdinal(a.StringValue, b.StringValue) == 0;
                default: return ReferenceEquals(a, b);
            }
        }

        /// <summary>JS <c>a === 수</c>.</summary>
        public static bool Is(JsNode a, double b)
        {
            return a.IsNumber && a.NumberValue == b;
        }

        /// <summary>JS <c>a === '글'</c>.</summary>
        public static bool Is(JsNode a, string b)
        {
            return a.IsString && string.CompareOrdinal(a.StringValue, b) == 0;
        }

        /// <summary>JS <c>a || b</c>.</summary>
        public static JsNode Or(JsNode a, JsNode b)
        {
            return a.Truthy() ? a : b;
        }
    }
}
