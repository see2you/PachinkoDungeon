using System;
using System.Collections.Generic;

namespace PD.Core
{
    /// <summary>
    /// JS <c>Array.prototype.sort(비교 함수)</c>와 같은 결과의 정렬. V8의 정렬(TimSort)은 같은 값끼리 원래 차례를 지킨다(안정 정렬).
    /// C#의 <c>List.Sort</c>는 안정 정렬이 아니라 같은 값끼리의 차례가 달라질 수 있어 이것을 쓴다.
    /// 비교 함수가 늘 같은 답을 내면(규칙의 비교 함수는 모두 그렇다) 안정 정렬의 결과는 하나뿐이라 V8과 같다.
    /// 비교 함수가 NaN을 내면 0으로 본다 (원래 차례를 둔다).
    /// </summary>
    public static class JsSort
    {
        /// <summary>제자리에서 정렬한다. <paramref name="cmp"/>는 JS의 비교 함수: 음수면 a가 앞, 양수면 b가 앞.</summary>
        public static void Sort<T>(List<T> list, Func<T, T, double> cmp)
        {
            int n = list.Count;
            if (n < 2) return;
            var a = list.ToArray();
            var tmp = new T[n];
            MergeSort(a, tmp, 0, n, cmp);
            for (int i = 0; i < n; i++) list[i] = a[i];
        }

        static void MergeSort<T>(T[] a, T[] tmp, int lo, int hi, Func<T, T, double> cmp)
        {
            if (hi - lo < 2) return;
            if (hi - lo <= 16)
            {
                // 짧으면 넣기 정렬 (안정)
                for (int i = lo + 1; i < hi; i++)
                {
                    T x = a[i];
                    int j = i - 1;
                    while (j >= lo && cmp(a[j], x) > 0)
                    {
                        a[j + 1] = a[j];
                        j--;
                    }
                    a[j + 1] = x;
                }
                return;
            }
            int mid = lo + (hi - lo) / 2;
            MergeSort(a, tmp, lo, mid, cmp);
            MergeSort(a, tmp, mid, hi, cmp);
            if (!(cmp(a[mid - 1], a[mid]) > 0)) return;
            int p = lo, q = mid, k = lo;
            while (p < mid && q < hi)
            {
                if (cmp(a[p], a[q]) > 0) tmp[k++] = a[q++];
                else tmp[k++] = a[p++];
            }
            while (p < mid) tmp[k++] = a[p++];
            while (q < hi) tmp[k++] = a[q++];
            Array.Copy(tmp, lo, a, lo, hi - lo);
        }
    }
}
