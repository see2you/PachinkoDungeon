using System;
using System.Collections.Generic;

namespace PD.Core
{
    /// <summary>
    /// JS 객체를 사전으로 쓸 때의 차례를 그대로 지키는 사전 (<c>{}</c>에 <c>o[k] = v</c>, <c>delete o[k]</c>, <c>for (k in o)</c>, <c>Object.keys(o)</c>).
    /// JS의 차례: 배열 번호 꼴의 열쇠("0", "17" 등 2^32 − 1보다 작은 정수의 글)는 수가 작은 것부터, 그 밖의 열쇠는 처음 넣은 차례.
    /// 이미 있는 열쇠에 값을 다시 넣으면 자리는 그대로이고, 지웠다가 다시 넣으면 맨 뒤로 간다.
    /// 규칙에서 차례가 결과를 바꾸는 곳이 있다 (예: 장비 고르기의 같은 값끼리의 차례, 추천 장착이 고르는 장비). 그래서 C#의 Dictionary(차례를 약속하지 않는다) 대신 이것을 쓴다.
    /// </summary>
    public sealed class JsDict<T>
    {
        readonly Dictionary<string, T> _values = new Dictionary<string, T>(StringComparer.Ordinal);
        readonly SortedDictionary<uint, string> _index = new SortedDictionary<uint, string>();
        readonly LinkedList<string> _order = new LinkedList<string>();
        readonly Dictionary<string, LinkedListNode<string>> _nodes = new Dictionary<string, LinkedListNode<string>>(StringComparer.Ordinal);

        public int Count
        {
            get { return _values.Count; }
        }

        public bool ContainsKey(string key)
        {
            return _values.ContainsKey(key);
        }

        public bool TryGetValue(string key, out T value)
        {
            return _values.TryGetValue(key, out value);
        }

        /// <summary>없으면 <paramref name="fallback"/> (JS에서 없는 열쇠는 undefined).</summary>
        public T Get(string key, T fallback = default(T))
        {
            T v;
            return _values.TryGetValue(key, out v) ? v : fallback;
        }

        /// <summary>읽기는 없으면 예외, 쓰기는 없으면 넣는다 (JS의 차례대로).</summary>
        public T this[string key]
        {
            get
            {
                T v;
                if (!_values.TryGetValue(key, out v)) throw new KeyNotFoundException("열쇠가 없다: " + key);
                return v;
            }
            set
            {
                if (_values.ContainsKey(key))
                {
                    _values[key] = value;
                    return;
                }
                _values.Add(key, value);
                uint idx;
                if (IsArrayIndex(key, out idx)) _index.Add(idx, key);
                else _nodes.Add(key, _order.AddLast(key));
            }
        }

        /// <summary>JS <c>delete o[k]</c>. 있었으면 참.</summary>
        public bool Remove(string key)
        {
            if (!_values.Remove(key)) return false;
            uint idx;
            if (IsArrayIndex(key, out idx)) _index.Remove(idx);
            else
            {
                _order.Remove(_nodes[key]);
                _nodes.Remove(key);
            }
            return true;
        }

        public void Clear()
        {
            _values.Clear();
            _index.Clear();
            _order.Clear();
            _nodes.Clear();
        }

        /// <summary>JS <c>Object.keys(o)</c>: 지금의 열쇠를 차례대로 베낀 목록 (돌면서 지우거나 넣어도 된다).</summary>
        public List<string> Keys()
        {
            var list = new List<string>(_values.Count);
            foreach (var kv in _index) list.Add(kv.Value);
            foreach (string k in _order) list.Add(k);
            return list;
        }

        /// <summary>JS 객체 하나를 그대로 베낀 것 (<c>Object.assign({}, o)</c>). 값은 얕게 베낀다.</summary>
        public JsDict<T> Clone()
        {
            var d = new JsDict<T>();
            foreach (string k in Keys()) d[k] = _values[k];
            return d;
        }

        /// <summary>
        /// JS의 배열 번호 꼴인가: "0"이거나 0으로 시작하지 않는 십진수이고 2^32 − 1보다 작다 (ECMAScript의 array index).
        /// </summary>
        public static bool IsArrayIndex(string key, out uint index)
        {
            index = 0;
            if (string.IsNullOrEmpty(key) || key.Length > 10) return false;
            if (key[0] == '0') return key.Length == 1;
            ulong v = 0;
            foreach (char c in key)
            {
                if (c < '0' || c > '9') return false;
                v = v * 10 + (ulong)(c - '0');
            }
            if (v >= 4294967295UL) return false;
            index = (uint)v;
            return true;
        }
    }
}
