// JS Array.prototype.sort under its JS name: in place, stable (equal elements keep their order, as the spec has required
// since ES2019), returns the list. The comparator reads like the JS one (negative: a first; NaN counts as 0). It is a
// merge sort, so every consistent comparator gives the same order as any JS engine. A shuffle is shuffle(list, rng), not a
// random comparator. Don't use List.Sort / Array.Sort with a comparator for a port: they aren't stable.
// new in C#, not in pixelfx
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public static partial class Px
    {
        /// <summary>JS <c>list.sort(cmp)</c> on an array: in place, stable, returns the array.</summary>
        public static T[] sort<T>(T[] list, Func<T, T, double> cmp)
        {
            StableSort<T>.Sort(list, cmp);
            return list;
        }

        /// <summary>JS <c>list.sort(cmp)</c> on a List: in place, stable, returns the list.</summary>
        public static List<T> sort<T>(List<T> list, Func<T, T, double> cmp)
        {
            StableSort<T>.Sort(list, cmp);
            return list;
        }

        /// <summary>Fisher–Yates: shuffles in place with r (n - 1 draws), returns the list.</summary>
        public static IList<T> shuffle<T>(IList<T> list, Rng r)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = (int)Math.Floor(r.next() * (i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }

    internal static class StableSort<T>
    {
        private const int Insertion = 12;

        public static void Sort(IList<T> list, Func<T, T, double> cmp)
        {
            var n = list.Count;
            if (n < 2) return;
            var a = new T[n];
            list.CopyTo(a, 0);
            var tmp = new T[n];
            sort(a, tmp, 0, n, cmp);
            for (var i = 0; i < n; i++) list[i] = a[i];
        }

        // b goes before a only when the comparator says so (NaN counts as 0, like JS)
        private static bool after(Func<T, T, double> cmp, T a, T b) => cmp(a, b) > 0;

        private static void sort(T[] a, T[] tmp, int lo, int hi, Func<T, T, double> cmp)
        {
            if (hi - lo <= Insertion)
            {
                for (var i = lo + 1; i < hi; i++)
                {
                    var x = a[i];
                    var j = i - 1;
                    while (j >= lo && after(cmp, a[j], x))
                    {
                        a[j + 1] = a[j];
                        j--;
                    }
                    a[j + 1] = x;
                }
                return;
            }
            var mid = (lo + hi) >> 1;
            sort(a, tmp, lo, mid, cmp);
            sort(a, tmp, mid, hi, cmp);
            if (!after(cmp, a[mid - 1], a[mid])) return;
            Array.Copy(a, lo, tmp, lo, mid - lo);
            int l = lo, r = mid, k = lo;
            while (l < mid && r < hi) a[k++] = after(cmp, tmp[l], a[r]) ? a[r++] : tmp[l++];
            while (l < mid) a[k++] = tmp[l++];
        }
    }
}
