namespace PD.Core
{
    /// <summary>
    /// 씨앗을 받는 난수. HTML 빌드의 <c>tools/sim_dungeon.js</c>의 <c>makeRand</c>,
    /// <c>tools/test_rules.js</c>의 <c>lcg</c>와 같은 알고리즘이다:
    /// <code>
    /// let s = seed &gt;&gt;&gt; 0;
    /// return function () { s = (s * 1664525 + 1013904223) &gt;&gt;&gt; 0; return s / 4294967296; };
    /// </code>
    /// JS에서 <c>s * 1664525 + 1013904223</c>는 2^53보다 작아 정확하고, <c>&gt;&gt;&gt; 0</c>은 2^32로 나눈 나머지다.
    /// C#의 uint 곱셈과 덧셈(넘치면 2^32로 감긴다)이 같은 값을 낸다. 나눗셈은 2의 거듭제곱이라 double로 정확하다.
    /// 같은 씨앗에서 HTML과 같은 수열이 나온다 (테스트: <c>Tests/Golden/u2a_rng.json</c>).
    /// </summary>
    public sealed class Lcg : IRandom
    {
        const uint Mul = 1664525u;
        const uint Add = 1013904223u;
        const double Div = 4294967296.0;

        uint _s;

        /// <summary>씨앗이 이미 uint일 때.</summary>
        public Lcg(uint seed)
        {
            _s = seed;
        }

        /// <summary>
        /// JS 수를 씨앗으로 받을 때. JS의 <c>seed &gt;&gt;&gt; 0</c>(ToUint32)과 같게 바꾼다
        /// (소수는 0 쪽으로 자르고, 음수와 2^32 이상은 2^32로 감는다. NaN과 무한은 0).
        /// </summary>
        public static Lcg FromJsNumber(double seed)
        {
            return new Lcg(JsNum.ToUint32(seed));
        }

        /// <summary>지금 상태. 다음 <see cref="Next"/>는 이 값에서 한 걸음 간다. 저장에 쓸 수 있다.</summary>
        public uint State
        {
            get { return _s; }
        }

        public double Next()
        {
            unchecked
            {
                _s = _s * Mul + Add;
            }
            return _s / Div;
        }
    }
}
