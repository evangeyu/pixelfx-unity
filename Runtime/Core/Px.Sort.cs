// JS Array.prototype.sort exactly as V8 runs it (v8/third_party/v8/builtins/array-sort.tq): TimSort with binary
// insertion sort up to the min run, and galloping merges. The comparator is called with the same arguments in the
// same order as in V8, so even an inconsistent comparator (`() => R.next() - 0.5`, a shuffle) gives V8's result
// and draws the same random numbers. Sorts in place and returns the list. Never use List.Sort for a port.
// port-of: pixelfx-godot godot/addons/pixelfx/core/sort.gd (itself a port of V8's array-sort.tq)
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public static partial class Px
    {
        /// <summary>JS <c>list.sort(cmp)</c> on an array: in place, V8's TimSort, returns the array.</summary>
        public static T[] sort<T>(T[] list, Func<T, T, double> cmp)
        {
            JsSort<T>.Sort(list, cmp);
            return list;
        }

        /// <summary>JS <c>list.sort(cmp)</c> on a List.</summary>
        public static List<T> sort<T>(List<T> list, Func<T, T, double> cmp)
        {
            JsSort<T>.Sort(list, cmp);
            return list;
        }
    }

    internal sealed class JsSort<T>
    {
        private const int MinGallopInit = 7;

        private readonly IList<T> _a;
        private readonly Func<T, T, double> _cmp;
        private readonly List<int> _runBase = new();
        private readonly List<int> _runLen = new();
        private int _minGallop = MinGallopInit;

        private JsSort(IList<T> a, Func<T, T, double> cmp)
        {
            _a = a;
            _cmp = cmp;
        }

        public static void Sort(IList<T> list, Func<T, T, double> cmp)
        {
            var n = list.Count;
            if (n < 2) return;
            var s = new JsSort<T>(list, cmp);
            var remaining = n;
            var low = 0;
            var minRun = MinRun(remaining);
            while (remaining != 0)
            {
                var cur = s.CountAndMakeRun(low, low + remaining);
                if (cur < minRun)
                {
                    var forced = Math.Min(minRun, remaining);
                    s.BinaryInsertionSort(low, low + cur, low + forced);
                    cur = forced;
                }
                s._runBase.Add(low);
                s._runLen.Add(cur);
                s.MergeCollapse();
                low += cur;
                remaining -= cur;
            }
            s.MergeForceCollapse();
        }

        private double Compare(T x, T y)
        {
            var v = _cmp(x, y);
            return double.IsNaN(v) ? 0 : v;
        }

        private static int MinRun(int nArg)
        {
            var n = nArg;
            var r = 0;
            while (n >= 64)
            {
                r |= n & 1;
                n >>= 1;
            }
            return n + r;
        }

        private static void Reverse(IList<T> a, int from, int to)
        {
            var lo = from;
            var hi = to - 1;
            while (lo < hi)
            {
                (a[lo], a[hi]) = (a[hi], a[lo]);
                lo++;
                hi--;
            }
        }

        private int CountAndMakeRun(int lowArg, int high)
        {
            var low = lowArg + 1;
            if (low == high) return 1;
            var run = 2;
            var elLow = _a[low];
            var elPre = _a[low - 1];
            var order = Compare(elLow, elPre);
            var desc = order < 0;
            var prev = elLow;
            for (var idx = low + 1; idx < high; idx++)
            {
                var cur = _a[idx];
                order = Compare(cur, prev);
                if (desc)
                {
                    if (order >= 0) break;
                }
                else if (order < 0)
                {
                    break;
                }
                prev = cur;
                run++;
            }
            if (desc) Reverse(_a, lowArg, lowArg + run);
            return run;
        }

        private void BinaryInsertionSort(int low, int startArg, int high)
        {
            var start = low == startArg ? startArg + 1 : startArg;
            for (; start < high; start++)
            {
                var left = low;
                var right = start;
                var pivot = _a[start];
                while (left < right)
                {
                    var mid = left + ((right - left) >> 1);
                    var order = Compare(pivot, _a[mid]);
                    if (order < 0) right = mid;
                    else left = mid + 1;
                }
                for (var p = start; p > left; p--) _a[p] = _a[p - 1];
                _a[left] = pivot;
            }
        }

        private bool Invariant(int n)
        {
            if (n < 2) return true;
            return _runLen[n - 2] > _runLen[n - 1] + _runLen[n];
        }

        private void MergeCollapse()
        {
            while (_runLen.Count > 1)
            {
                var n = _runLen.Count - 2;
                if (!Invariant(n + 1) || !Invariant(n))
                {
                    if (_runLen[n - 1] < _runLen[n + 1]) n--;
                    MergeAt(n);
                }
                else if (_runLen[n] <= _runLen[n + 1])
                {
                    MergeAt(n);
                }
                else
                {
                    break;
                }
            }
        }

        private void MergeForceCollapse()
        {
            while (_runLen.Count > 1)
            {
                var n = _runLen.Count - 2;
                if (n > 0 && _runLen[n - 1] < _runLen[n + 1]) n--;
                MergeAt(n);
            }
        }

        private void MergeAt(int i)
        {
            var size = _runLen.Count;
            var baseA = _runBase[i];
            var lenA = _runLen[i];
            var baseB = _runBase[i + 1];
            var lenB = _runLen[i + 1];
            _runLen[i] = lenA + lenB;
            if (i == size - 3)
            {
                _runBase[i + 1] = _runBase[i + 2];
                _runLen[i + 1] = _runLen[i + 2];
            }
            _runBase.RemoveAt(_runBase.Count - 1);
            _runLen.RemoveAt(_runLen.Count - 1);
            // where does b start in a? elements in a before that are already in place
            var k = GallopRight(_a, _a[baseB], baseA, lenA, 0);
            baseA += k;
            lenA -= k;
            if (lenA == 0) return;
            // where does a end in b? elements in b after that are already in place
            lenB = GallopLeft(_a, _a[baseA + lenA - 1], baseB, lenB, lenB - 1);
            if (lenB == 0) return;
            if (lenA <= lenB) MergeLow(baseA, lenA, baseB, lenB);
            else MergeHigh(baseA, lenA, baseB, lenB);
        }

        private int GallopLeft(IList<T> arr, T key, int @base, int length, int hint)
        {
            var last = 0;
            var ofs = 1;
            var order = Compare(arr[@base + hint], key);
            if (order < 0)
            {
                var maxOfs = length - hint;
                while (ofs < maxOfs)
                {
                    order = Compare(arr[@base + hint + ofs], key);
                    if (order >= 0) break;
                    last = ofs;
                    ofs = (ofs << 1) + 1;
                }
                if (ofs > maxOfs) ofs = maxOfs;
                last += hint;
                ofs += hint;
            }
            else
            {
                var maxOfs = hint + 1;
                while (ofs < maxOfs)
                {
                    order = Compare(arr[@base + hint - ofs], key);
                    if (order < 0) break;
                    last = ofs;
                    ofs = (ofs << 1) + 1;
                }
                if (ofs > maxOfs) ofs = maxOfs;
                var tmp = last;
                last = hint - ofs;
                ofs = hint - tmp;
            }
            last++;
            while (last < ofs)
            {
                var m = last + ((ofs - last) >> 1);
                order = Compare(arr[@base + m], key);
                if (order < 0) last = m + 1;
                else ofs = m;
            }
            return ofs;
        }

        private int GallopRight(IList<T> arr, T key, int @base, int length, int hint)
        {
            var last = 0;
            var ofs = 1;
            var order = Compare(key, arr[@base + hint]);
            if (order < 0)
            {
                var maxOfs = hint + 1;
                while (ofs < maxOfs)
                {
                    order = Compare(key, arr[@base + hint - ofs]);
                    if (order >= 0) break;
                    last = ofs;
                    ofs = (ofs << 1) + 1;
                }
                if (ofs > maxOfs) ofs = maxOfs;
                var tmp = last;
                last = hint - ofs;
                ofs = hint - tmp;
            }
            else
            {
                var maxOfs = length - hint;
                while (ofs < maxOfs)
                {
                    order = Compare(key, arr[@base + hint + ofs]);
                    if (order < 0) break;
                    last = ofs;
                    ofs = (ofs << 1) + 1;
                }
                if (ofs > maxOfs) ofs = maxOfs;
                last += hint;
                ofs += hint;
            }
            last++;
            while (last < ofs)
            {
                var m = last + ((ofs - last) >> 1);
                order = Compare(key, arr[@base + m]);
                if (order < 0) ofs = m;
                else last = m + 1;
            }
            return ofs;
        }

        private static void Copy(IList<T> src, int srcPos, IList<T> dst, int dstPos, int length)
        {
            if (srcPos < dstPos)
            {
                var si = srcPos + length - 1;
                var di = dstPos + length - 1;
                while (si >= srcPos) dst[di--] = src[si--];
            }
            else
            {
                var si = srcPos;
                var di = dstPos;
                var to = srcPos + length;
                while (si < to) dst[di++] = src[si++];
            }
        }

        private static T[] Slice(IList<T> a, int from, int to)
        {
            var r = new T[to - from];
            for (var i = 0; i < r.Length; i++) r[i] = a[from + i];
            return r;
        }

        private void MergeLow(int baseA, int lenAArg, int baseB, int lenBArg)
        {
            var lenA = lenAArg;
            var lenB = lenBArg;
            var w = _a;
            var tmp = Slice(w, baseA, baseA + lenA);
            var dest = baseA;
            var ct = 0;
            var cb = baseB;
            w[dest++] = w[cb++];
            var copyB = false;
            lenB--;
            if (lenB == 0)
            {
            }
            else if (lenA == 1)
            {
                copyB = true;
            }
            else
            {
                var minGallop = _minGallop;
                var done = false;
                while (!done)
                {
                    var winsA = 0;
                    var winsB = 0;
                    // straightforward merge until one run appears to win consistently
                    while (true)
                    {
                        var order = Compare(w[cb], tmp[ct]);
                        if (order < 0)
                        {
                            w[dest++] = w[cb++];
                            winsB++;
                            lenB--;
                            winsA = 0;
                            if (lenB == 0)
                            {
                                done = true;
                                break;
                            }
                            if (winsB >= minGallop) break;
                        }
                        else
                        {
                            w[dest++] = tmp[ct++];
                            winsA++;
                            lenA--;
                            winsB = 0;
                            if (lenA == 1)
                            {
                                copyB = true;
                                done = true;
                                break;
                            }
                            if (winsA >= minGallop) break;
                        }
                    }
                    if (done) break;
                    // galloping
                    minGallop++;
                    var first = true;
                    while (winsA >= MinGallopInit || winsB >= MinGallopInit || first)
                    {
                        first = false;
                        minGallop = Math.Max(1, minGallop - 1);
                        _minGallop = minGallop;
                        winsA = GallopRight(tmp, w[cb], ct, lenA, 0);
                        if (winsA > 0)
                        {
                            Copy(tmp, ct, w, dest, winsA);
                            dest += winsA;
                            ct += winsA;
                            lenA -= winsA;
                            if (lenA == 1)
                            {
                                copyB = true;
                                done = true;
                                break;
                            }
                            if (lenA == 0)
                            {
                                done = true;
                                break;
                            }
                        }
                        w[dest++] = w[cb++];
                        lenB--;
                        if (lenB == 0)
                        {
                            done = true;
                            break;
                        }
                        winsB = GallopLeft(w, tmp[ct], cb, lenB, 0);
                        if (winsB > 0)
                        {
                            Copy(w, cb, w, dest, winsB);
                            dest += winsB;
                            cb += winsB;
                            lenB -= winsB;
                            if (lenB == 0)
                            {
                                done = true;
                                break;
                            }
                        }
                        w[dest++] = tmp[ct++];
                        lenA--;
                        if (lenA == 1)
                        {
                            copyB = true;
                            done = true;
                            break;
                        }
                    }
                    if (done) break;
                    minGallop++;
                    _minGallop = minGallop;
                }
            }
            if (copyB)
            {
                // the last element of run a belongs at the end of the merge
                Copy(w, cb, w, dest, lenB);
                w[dest + lenB] = tmp[ct];
            }
            else if (lenA > 0)
            {
                Copy(tmp, ct, w, dest, lenA);
            }
        }

        private void MergeHigh(int baseA, int lenAArg, int baseB, int lenBArg)
        {
            var lenA = lenAArg;
            var lenB = lenBArg;
            var w = _a;
            var tmp = Slice(w, baseB, baseB + lenB);
            var dest = baseB + lenB - 1;
            var ct = lenB - 1;
            var ca = baseA + lenA - 1;
            w[dest--] = w[ca--];
            var copyA = false;
            lenA--;
            if (lenA == 0)
            {
            }
            else if (lenB == 1)
            {
                copyA = true;
            }
            else
            {
                var minGallop = _minGallop;
                var done = false;
                while (!done)
                {
                    var winsA = 0;
                    var winsB = 0;
                    while (true)
                    {
                        var order = Compare(tmp[ct], w[ca]);
                        if (order < 0)
                        {
                            w[dest--] = w[ca--];
                            winsA++;
                            lenA--;
                            winsB = 0;
                            if (lenA == 0)
                            {
                                done = true;
                                break;
                            }
                            if (winsA >= minGallop) break;
                        }
                        else
                        {
                            w[dest--] = tmp[ct--];
                            winsB++;
                            lenB--;
                            winsA = 0;
                            if (lenB == 1)
                            {
                                copyA = true;
                                done = true;
                                break;
                            }
                            if (winsB >= minGallop) break;
                        }
                    }
                    if (done) break;
                    minGallop++;
                    var first = true;
                    while (winsA >= MinGallopInit || winsB >= MinGallopInit || first)
                    {
                        first = false;
                        minGallop = Math.Max(1, minGallop - 1);
                        _minGallop = minGallop;
                        var k = GallopRight(w, tmp[ct], baseA, lenA, lenA - 1);
                        winsA = lenA - k;
                        if (winsA > 0)
                        {
                            dest -= winsA;
                            ca -= winsA;
                            Copy(w, ca + 1, w, dest + 1, winsA);
                            lenA -= winsA;
                            if (lenA == 0)
                            {
                                done = true;
                                break;
                            }
                        }
                        w[dest--] = tmp[ct--];
                        lenB--;
                        if (lenB == 1)
                        {
                            copyA = true;
                            done = true;
                            break;
                        }
                        k = GallopLeft(tmp, w[ca], 0, lenB, lenB - 1);
                        winsB = lenB - k;
                        if (winsB > 0)
                        {
                            dest -= winsB;
                            ct -= winsB;
                            Copy(tmp, ct + 1, w, dest + 1, winsB);
                            lenB -= winsB;
                            if (lenB == 1)
                            {
                                copyA = true;
                                done = true;
                                break;
                            }
                            if (lenB == 0)
                            {
                                done = true;
                                break;
                            }
                        }
                        w[dest--] = w[ca--];
                        lenA--;
                        if (lenA == 0)
                        {
                            done = true;
                            break;
                        }
                    }
                    if (done) break;
                    minGallop++;
                    _minGallop = minGallop;
                }
            }
            if (copyA)
            {
                // the first element of run b belongs at the front of the merge
                dest -= lenA;
                ca -= lenA;
                Copy(w, ca + 1, w, dest + 1, lenA);
                w[dest] = tmp[ct];
            }
            else if (lenB > 0)
            {
                Copy(tmp, 0, w, dest - (lenB - 1), lenB);
            }
        }
    }
}
