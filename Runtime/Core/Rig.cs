// The character who acts: a real skeleton in 3D, drawn down to pixels the way Dead Cells makes its sprites. Bones have
// fixed lengths and hang from each other, pelvis to spine to chest to shoulders, so the body can twist, bend and turn round,
// and depth decides what's in front. A pose only says where the hands and feet should be and how the body is carrying
// itself; the solver works out every joint, and the renderer shades it into a few flat tones with one clean ink line.
//
// Coordinates: x right, y up, z towards the viewer, in pixels, the feet at the origin. Poses are in screen terms (y negative
// is up), as effects are. The character faces +x with his right side towards the viewer, so the right hand is the near one.
//
// A rendered pose also knows, for each of its pixels, which pixel of the standing character it came from (`src`). That
// is what lets an effect drawn on the standing body (frost, poison, a scan line) follow the body wherever it goes.
//
// C#: vectors are double[3] and matrices double[9], as in the JS; the scratch buffers (Float32Arrays there) are double[]
// here. posed() caches renders by the pose's rounded fields, like the JS: what it returns depends on what was
// drawn before (clearCache() starts afresh).
// port-of: src/core/rig.js@525b7145624f53722fde335503cdf271d3958ca5
using System;
using System.Collections.Generic;
using System.Globalization;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>The pixels of a pose, in local space with the feet at (0, 0).</summary>
    public sealed class Posed
    {
        public int n;
        public short[] xs, ys, src;
        public int[] color;
        public byte[] ink;
        public double x0, y0, x1, y1, z;
    }

    /// <summary>One part of posedParts(): drawn alone, with its own outline.</summary>
    public sealed class PosedPart
    {
        public string name;
        public int part, n;
        public short[] xs, ys;
        public int[] color;
        public double cx, cy, z;
    }

    /// <summary>skeleton(): joints by name ([x, y, z], y down), bones as [from, to], the joints a pose moves.</summary>
    public sealed class Skeleton
    {
        public Dictionary<string, double[]> joints;
        public string[][] bones;
        public string[] handles;
    }

    /// <summary>What a weapon is: where the other hand goes (two), whether its handle lies across it, how it's drawn.</summary>
    public sealed class Weapon
    {
        public double two = double.NaN;
        public bool across;
        public Action<Rig.Grip, Pose, double[]> draw;
    }

    public static class Rig
    {
        private static readonly Dictionary<string, int> PAL = makePal();

        private static Dictionary<string, int> makePal()
        {
            var o = new Dictionary<string, int>();
            foreach (var kv in DUMMY_PAL) o[kv.Key.ToString()] = hex(kv.Value);
            return o;
        }

        private static readonly int INK_ = PAL["k"], SEAM = PAL["J"], MARK = PAL["m"];
        // plates and joints: lit to dark
        private static readonly int[] SHELL = { PAL["A"], PAL["B"], PAL["C"], PAL["D"] }, CORE = { PAL["E"], PAL["F"], PAL["G"], PAL["G"] };
        private const double DEG = Math.PI / 180;
        private const int W0 = 24, H0 = 38;

        // ---- vectors and turns
        private static double[] add(double[] a, double[] b) => new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] };
        private static double[] sub(double[] a, double[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double[] mul(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };
        private static double dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double[] cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        private static double len(double[] a) => hypot(a[0], a[1], a[2]);
        private static double[] unit(double[] a) => mul(a, 1 / orE6(len(a)));
        private static double orE6(double x) => truthy(x) ? x : 1e-6;
        private static double[] V(double x, double y, double z) => new[] { x, y, z };

        private static double[] rotY(double t)
        {
            double c = cos(t), s = sin(t);
            return new[] { c, 0, s, 0, 1, 0, -s, 0, c };
        }

        private static double[] rotZ(double t)
        {
            double c = cos(t), s = sin(t);
            return new[] { c, -s, 0, s, c, 0, 0, 0, 1 };
        }

        private static double[] mm(double[] A, double[] B)
        {
            var o = new double[9];
            for (var r = 0; r < 3; r++)
                for (var c = 0; c < 3; c++) o[r * 3 + c] = A[r * 3] * B[c] + A[r * 3 + 1] * B[3 + c] + A[r * 3 + 2] * B[6 + c];
            return o;
        }

        private static double[] mv(double[] M, double[] v) => new[] { M[0] * v[0] + M[1] * v[1] + M[2] * v[2], M[3] * v[0] + M[4] * v[1] + M[5] * v[2], M[6] * v[0] + M[7] * v[1] + M[8] * v[2] };
        private static double[] tv(double[] M, double[] v) => new[] { M[0] * v[0] + M[3] * v[1] + M[6] * v[2], M[1] * v[0] + M[4] * v[1] + M[7] * v[2], M[2] * v[0] + M[5] * v[1] + M[8] * v[2] };
        private static double clamp01(double v) => Math.Max(0, Math.Min(1, v));

        // ---- the body's measurements, in pixels
        private const double Mpelvis = 19.7, Mspine1 = 2.8, Mspine2 = 4.6, MshoulderUp = 2.5, MshoulderOut = 5.9, MneckUp = 4.0, MheadUp = 3.1;
        private const double MhipDown = 1.1, MhipOut = 2.8, Mthigh = 8.6, Mshin = 8.3, Mupper = 7.6, Mfore = 7.4, Mturn = 36 * DEG;

        /// <summary>Standing easy, in screen terms: hands and feet are where they should end up, y negative is up.</summary>
        public static readonly Pose STAND = Pose.of("lean", 0, "crouch", 0, "yaw", 0, "fx", -3, "fy", -15, "bx", 5, "by", -15, "ffx", -2, "ffy", -4, "fbx", 3, "fby", -4);

        // ---- solving a pose: from where the hands and feet should be, to every joint
        private sealed class IK
        {
            public double[] joint, end, u, v;
        }

        private static IK ik(double[] a, double[] target, double L1, double L2, double[] pole)
        {
            var to = sub(target, a);
            var d = len(to);
            var reach = L1 + L2 - 0.02;
            if (d > reach)
            {
                to = mul(to, reach / d);
                d = reach;
            }
            var u = unit(to);
            double along = (L1 * L1 - L2 * L2 + d * d) / (2 * d), h = Math.Sqrt(Math.Max(0, L1 * L1 - along * along));
            var v = sub(pole, mul(u, dot(pole, u)));
            v = len(v) < 1e-4 ? unit(cross(u, V(0, 0, 1))) : unit(v);
            return new IK { joint = add(a, add(mul(u, along), mul(v, h))), end = add(a, to), u = u, v = v };
        }

        internal sealed class RFrame
        {
            public double[] t, R;
            public RFrame(double[] t, double[] R) { this.t = t; this.R = R; }
        }

        // a frame along a bone: its local x runs down the bone
        private static RFrame boneFrame(double[] a, double[] b, double[] pole)
        {
            var x = unit(sub(b, a));
            var y = sub(pole, mul(x, dot(pole, x)));
            y = len(y) < 1e-4 ? unit(cross(x, V(0, 0, 1))) : unit(y);
            var z = cross(x, y);
            return new RFrame(a, new[] { x[0], y[0], z[0], x[1], y[1], z[1], x[2], y[2], z[2] });
        }

        private static Weapon weaponOf(string name) => name != null && WEAPONS.TryGetValue(name, out var w) ? w : null;

        private sealed class Solved
        {
            public Dictionary<string, RFrame> B;
            public Weapon W, OW;
            public Pose q;
            public double[] axis, side, sN, sF, hipN, hipF;
            public IK armN, armF, legN, legF;
            public double turn;
        }

        private static Solved solve(Pose pose)
        {
            var q = STAND.with(pose);
            var lean = q.num("lean");
            Weapon W = q.flag("weapon") ? weaponOf(q.str("weapon")) : null, OW = q.flag("offWeapon") ? weaponOf(q.str("offWeapon")) : null;
            double sa = q.num("sa", 0), wl = q.num("wl", 1), axisZ = Math.Sqrt(Math.Max(0, 1 - wl * wl)) * q.num("wz", 1);
            double[] axis = { cos(sa) * wl, -sin(sa) * wl, axisZ }, side = { -sin(sa), -cos(sa), 0 };
            var two = q.flag("two") && W != null;
            var nearZ = q.num("fz", two ? 3 : 4.5);
            // how the chest is turned follows the hands: a hand driving forward brings its shoulder round; one drawn back opens him up
            double fwd = (q.num("fx") - STAND.num("fx")) / 24, farFwd = two ? 0 : (q.num("bx") - STAND.num("bx")) / 22;
            var turn = Mturn + (fwd >= 0 ? -44 * DEG * Math.Min(1, fwd) : 28 * DEG * Math.Min(1, -fwd * 1.8));
            turn += (farFwd > 0 ? 34 * DEG * Math.Min(1, farFwd) : 0) + q.num("twist", 0) * 4 * DEG;
            if (q.has("turn")) turn = q.num("turn");
            double hipTurn = Mturn + (turn - Mturn) * 0.45, tilt = Math.Atan2(lean, 13);
            double[] Rp = mm(rotZ(-tilt * 0.25), rotY(-hipTurn)), Rc = mm(rotZ(-tilt), rotY(-turn));
            // feet first: the pelvis sinks if that's what it takes for both legs to reach them
            double[] ankleN = { q.num("ffx"), -q.num("ffy") - 1.8, q.num("fzz", 2.4) }, ankleF = { q.num("fbx"), -q.num("fby") - 1.8, q.num("bzz", -2.4) };
            double[] pelvis = { lean * 0.2, Mpelvis - q.num("crouch"), 0 };
            double[] hipAt(double s) => add(pelvis, mv(Rp, V(0, -MhipDown, s * MhipOut)));
            var maxLeg = (Mthigh + Mshin) * 0.995;
            foreach (var (s, a) in new[] { (1.0, ankleN), (-1.0, ankleF) })
            {
                var h = hipAt(s);
                double dx = h[0] - a[0], dz = h[2] - a[2], flat = dx * dx + dz * dz;
                if (flat < maxLeg * maxLeg)
                {
                    var top = a[1] + Math.Sqrt(maxLeg * maxLeg - flat);
                    if (h[1] > top) pelvis = new[] { pelvis[0], pelvis[1] - (h[1] - top), pelvis[2] };
                }
            }
            var waist = add(pelvis, V(sin(tilt * 0.45) * Mspine1, cos(tilt * 0.45) * Mspine1, 0));
            var chest = add(waist, V(sin(tilt) * Mspine2, cos(tilt) * Mspine2, 0));
            var neck = add(chest, mv(Rc, V(0, MneckUp, 0)));
            // the head keeps looking where he's going: it takes only part of the lean and part of the turn
            double headTurn = Mturn * 0.9 + (turn - Mturn) * 0.35, nod = tilt * 0.35 + q.num("hy", 0) * 7 * DEG, roll = q.num("hx", 0) * 7 * DEG;
            var Rh = mm(rotZ(-nod - roll), rotY(-headTurn));
            var head = add(neck, mv(Rh, V(0.15, MheadUp, 0)));
            // the arms: shoulders reach a little towards a far hand
            double[] pick(double s, double[] target)
            {
                var base_ = add(chest, mv(Rc, V(0, MshoulderUp, s * MshoulderOut)));
                var to = sub(target, base_);
                var d = len(to);
                return add(base_, mul(unit(to), Math.Min(1.8, Math.Max(0, d - 11) * 0.35)));
            }
            double[] nearT = { q.num("fx"), -q.num("fy"), nearZ };
            var farT = two
                ? new[] { q.num("fx") + axis[0] * W.two, -q.num("fy") + axis[1] * W.two, nearZ + axis[2] * W.two }
                : new[] { q.num("bx"), -q.num("by"), q.num("bz", q.flag("armsFront") ? 5.5 : -4.5) };
            double[] sN = pick(1, nearT), sF = pick(-1, farT);
            double[] pole(double s, double[] T, double[] shoulder, double[] hold)
            {
                // elbows hang down and back; overhead they go out and forward
                var up = clamp01((T[1] - shoulder[1] + 2) / 10);
                var base_ = V(-0.55 + up * 1.1, -1 + up * 0.9, s * (0.45 + up * 0.5));
                if (hold == null) return base_;
                // holding something, the forearm wants to meet the handle side on: try round the circle, keep the best
                var u = unit(sub(T, shoulder));
                var best = base_;
                var score = double.PositiveInfinity;
                for (var i = 0; i < 16; i++)
                {
                    var a = (i / 16.0) * Math.PI * 2;
                    var x = unit(cross(u, V(0.3, 1, 0.2)));
                    var y = cross(u, x);
                    var v = add(mul(x, cos(a)), mul(y, sin(a)));
                    var A = ik(shoulder, T, Mupper, Mfore, v);
                    var f = unit(sub(A.end, A.joint));
                    var cost = Math.Abs(dot(f, hold)) * 0.7 + (1 - dot(unit(base_), v)) * 0.55;
                    if (cost < score)
                    {
                        score = cost;
                        best = v;
                    }
                }
                return best;
            }
            var holdN = W != null ? (W.across ? side : axis) : null;
            var holdF = two ? (W.across ? side : axis) : OW != null ? V(cos(q.num("sb", Math.PI)), -sin(q.num("sb", Math.PI)), 0) : null;
            IK armN = ik(sN, nearT, Mupper, Mfore, pole(1, nearT, sN, holdN)), armF = ik(sF, farT, Mupper, Mfore, pole(-1, farT, sF, holdF));
            // the legs: knees forward, a little out
            double[] kneePole(double s) => mv(Rp, V(1, 0, s * 0.35));
            double[] hipN = hipAt(1), hipF = hipAt(-1);
            IK legN = ik(hipN, ankleN, Mthigh, Mshin, kneePole(1)), legF = ik(hipF, ankleF, Mthigh, Mshin, kneePole(-1));
            double[] footDir(double s)
            {
                var t = hipTurn * 0.6 + s * 8 * DEG;
                return V(cos(t), 0, sin(t));
            }
            var B = new Dictionary<string, RFrame>
            {
                ["pelvis"] = new RFrame(pelvis, Rp), ["waist"] = new RFrame(waist, mm(rotZ(-tilt * 0.6), rotY(-(turn + hipTurn) / 2))), ["chest"] = new RFrame(chest, Rc), ["head"] = new RFrame(head, Rh), ["neck"] = new RFrame(neck, Rh),
                ["upperN"] = boneFrame(sN, armN.joint, armN.v), ["foreN"] = boneFrame(armN.joint, armN.end, armN.v), ["upperF"] = boneFrame(sF, armF.joint, armF.v), ["foreF"] = boneFrame(armF.joint, armF.end, armF.v),
                ["thighN"] = boneFrame(hipN, legN.joint, legN.v), ["shinN"] = boneFrame(legN.joint, legN.end, legN.v), ["thighF"] = boneFrame(hipF, legF.joint, legF.v), ["shinF"] = boneFrame(legF.joint, legF.end, legF.v),
            };
            B["footN"] = new RFrame(legN.end, mm(rotY(-Math.Atan2(footDir(1)[2], footDir(1)[0])), rotZ(q.flag("toeF") ? -55 * DEG : 0)));
            B["footF"] = new RFrame(legF.end, mm(rotY(-Math.Atan2(footDir(-1)[2], footDir(-1)[0])), rotZ(q.flag("toeB") ? -55 * DEG : 0)));
            return new Solved { B = B, W = W, OW = OW, q = q, axis = axis, side = side, armN = armN, armF = armF, legN = legN, legF = legF, sN = sN, sF = sF, hipN = hipN, hipF = hipF, turn = turn };
        }

        // ---- drawing: every part goes through one depth buffer
        private const int BW = 300, BH = 240, OX = 150, OY = 180; // the scratch grid, big enough for a raised scythe; feet at (OX, OY)
        private const int N = BW * BH;
        private static readonly double[] Zb = new double[N], Tone = new double[N];
        private static readonly sbyte[] Part = new sbyte[N], Mat = new sbyte[N], Fr = new sbyte[N];
        private static readonly int[] Col = new int[N];
        // finish()'s Maps, as arrays over the grid (only the pixels it touched are read)
        private static readonly int[] Tones = new int[N], Marks = new int[N];
        private static readonly List<int> touched = new List<int>();
        private static readonly double[] LIGHT = unit(V(-0.55, 0.72, 0.5));
        private static bool clipBody, clipWeapon;
        private static int curFrameIndex, onlyPart;
        private static readonly string[] FRAME_IDS = { "pelvis", "waist", "chest", "head", "neck", "upperN", "foreN", "upperF", "foreF", "thighN", "shinN", "thighF", "shinF", "footN", "footF" };

        private static void plot(int i, double z, double tone, int part, int mat, int color)
        {
            if (onlyPart != 0 && part != onlyPart) return;
            // JS writes past a typed array's end are no-ops
            if ((uint)i >= N) return;
            if (Part[i] == 0) touched.Add(i);
            else if (z <= Zb[i]) return;
            Zb[i] = z;
            Tone[i] = tone;
            Part[i] = (sbyte)part;
            Mat[i] = (sbyte)mat;
            Fr[i] = (sbyte)curFrameIndex;
            Col[i] = color;
        }

        private static void sphere(double[] c, double r, int part, int mat)
        {
            double x0 = Math.Floor(c[0] - r), x1 = Math.Ceiling(c[0] + r), y0 = Math.Floor(c[1] - r), y1 = Math.Ceiling(c[1] + r);
            for (var wy = y0; wy <= y1; wy++)
                for (var wx = x0; wx <= x1; wx++)
                {
                    double dx = wx - c[0], dy = wy - c[1], d2 = dx * dx + dy * dy;
                    if (d2 > r * r || (clipBody && wy < 1.5)) continue;
                    var dz = Math.Sqrt(r * r - d2);
                    var n = V(dx / r, dy / r, dz / r);
                    var i = (int)((OY - wy) * BW + (OX + wx));
                    plot(i, c[2] + dz, dot(n, LIGHT), part, mat, 0);
                }
        }

        private static void sweep(double[] a, double[] b, double ra, double rb, int part, int mat, double bulge = 0)
        {
            var n = Math.Max(2, Math.Ceiling(len(sub(b, a)) / 0.4));
            for (double k = 0; k <= n; k++)
            {
                var u = k / n;
                sphere(add(a, mul(sub(b, a), u)), ra + (rb - ra) * u + bulge * sin(u * Math.PI), part, mat);
            }
        }

        // an ellipsoid with radii r along the axes of frame R, seen along z
        private static void ellipsoid(double[] c, double[] R, double[] r, int part, int mat)
        {
            var big = Math.Max(Math.Max(r[0], r[1]), r[2]);
            double x0 = Math.Floor(c[0] - big), x1 = Math.Ceiling(c[0] + big), y0 = Math.Floor(c[1] - big), y1 = Math.Ceiling(c[1] + big);
            double[] D = { 1 / (r[0] * r[0]), 1 / (r[1] * r[1]), 1 / (r[2] * r[2]) };
            // A = R diag(D) R^T
            var A = new double[9];
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < 3; j++) A[i * 3 + j] = R[i * 3] * D[0] * R[j * 3] + R[i * 3 + 1] * D[1] * R[j * 3 + 1] + R[i * 3 + 2] * D[2] * R[j * 3 + 2];
            for (var wy = y0; wy <= y1; wy++)
                for (var wx = x0; wx <= x1; wx++)
                {
                    if (clipBody && wy < 1.5) continue;
                    double dx = wx - c[0], dy = wy - c[1];
                    double qa = A[8], qb = 2 * (A[2] * dx + A[5] * dy), qc = A[0] * dx * dx + 2 * A[1] * dx * dy + A[4] * dy * dy - 1, disc = qb * qb - 4 * qa * qc;
                    if (disc < 0) continue;
                    var dz = (-qb + Math.Sqrt(disc)) / (2 * qa);
                    var n = unit(V(A[0] * dx + A[1] * dy + A[2] * dz, A[3] * dx + A[4] * dy + A[5] * dz, A[6] * dx + A[7] * dy + A[8] * dz));
                    plot((int)((OY - wy) * BW + (OX + wx)), c[2] + dz, dot(n, LIGHT), part, mat, 0);
                }
        }

        // parts: each has its own number, so edges between them can be seen
        private static readonly (string name, int part)[] PARTS =
        {
            ("pelvis", 1), ("waist", 2), ("chest", 3), ("neck", 4), ("head", 5), ("face", 6), ("upperN", 7), ("elbowN", 8), ("foreN", 9), ("handN", 10),
            ("upperF", 11), ("elbowF", 12), ("foreF", 13), ("handF", 14), ("thighN", 15), ("kneeN", 16), ("shinN", 17), ("footN", 18),
            ("thighF", 19), ("kneeF", 20), ("shinF", 21), ("footF", 22), ("weapon", 23), ("offWeapon", 24),
        };

        private const int Ppelvis = 1, Pwaist = 2, Pchest = 3, Pneck = 4, Phead = 5, Pface = 6, PupperN = 7, PelbowN = 8, PforeN = 9, PhandN = 10;
        private const int PupperF = 11, PelbowF = 12, PforeF = 13, PhandF = 14, PthighN = 15, PkneeN = 16, PshinN = 17, PfootN = 18;
        private const int PthighF = 19, PkneeF = 20, PshinF = 21, PfootF = 22, Pweapon = 23, PoffWeapon = 24;

        private static void useFrame(string name) => curFrameIndex = Array.IndexOf(FRAME_IDS, name);

        private static void drawBody(Solved S)
        {
            var B = S.B;
            useFrame("pelvis");
            ellipsoid(add(B["pelvis"].t, mv(B["pelvis"].R, V(0, -0.2, 0))), B["pelvis"].R, V(2.9, 2.6, 4.2), Ppelvis, 0);
            useFrame("waist");
            sweep(B["pelvis"].t, B["chest"].t, 3, 3.3, Pwaist, 1);
            useFrame("chest");
            ellipsoid(add(B["chest"].t, mv(B["chest"].R, V(0.2, 0.9, 0))), B["chest"].R, V(3.4, 4.2, 5.5), Pchest, 0);
            useFrame("neck");
            sweep(B["neck"].t, add(B["neck"].t, mv(B["head"].R, V(0, 1.6, 0))), 1.25, 1.15, Pneck, 1);
            useFrame("head");
            ellipsoid(B["head"].t, B["head"].R, V(3, 3.3, 2.8), Phead, 0);
            ellipsoid(add(B["head"].t, mv(B["head"].R, V(0.85, -0.45, 0))), B["head"].R, V(2.4, 2.7, 2.35), Pface, 0);
            void arm(IK A, double[] sh, int up, int el, int fo, int ha, string nameU, string nameF)
            {
                useFrame(nameU);
                sphere(sh, 2.5, up, 0);
                sweep(sh, A.joint, 2.1, 1.6, up, 0);
                sphere(A.joint, 1.45, el, 1);
                useFrame(nameF);
                sweep(A.joint, A.end, 1.6, 1.2, fo, 0, 0.15);
                sphere(A.end, 1.9, ha, 0);
            }
            arm(S.armN, S.sN, PupperN, PelbowN, PforeN, PhandN, "upperN", "foreN");
            arm(S.armF, S.sF, PupperF, PelbowF, PforeF, PhandF, "upperF", "foreF");
            void leg(IK L, double[] hip, int th, int kn, int sh, int fo, string nameT, string nameS, string nameFt)
            {
                useFrame(nameT);
                sweep(hip, L.joint, 3.2, 2.2, th, 0);
                sphere(L.joint, 1.9, kn, 1);
                useFrame(nameS);
                sweep(L.joint, L.end, 2.15, 1.4, sh, 0, 0.4);
                useFrame(nameFt);
                double[] R = B[nameFt].R, a = B[nameFt].t;
                sweep(add(a, mv(R, V(-1.5, -0.6, 0))), add(a, mv(R, V(4.6, -1.1, 0))), 1.7, 1.25, fo, 0);
            }
            leg(S.legN, S.hipN, PthighN, PkneeN, PshinN, PfootN, "thighN", "shinN", "footN");
            leg(S.legF, S.hipF, PthighF, PkneeF, PshinF, PfootF, "thighF", "shinF", "footF");
        }

        // ---- what they hold: drawn along the handle from the fist, through the same depth buffer
        /// <summary>The JS `T` a weapon draws with: T.put(i along the handle, k across, color, lift), T.at(i, k).</summary>
        public sealed class Grip
        {
            private readonly double[] H, axis, side, n;
            private readonly int part;

            internal Grip(double[] H, double[] axis, double[] side, int part)
            {
                this.H = H;
                this.axis = axis;
                this.side = side;
                this.part = part;
                n = cross(axis, side);
            }

            public void put(double i, double k, int c, double lift = 0)
            {
                double x = H[0] + axis[0] * i + side[0] * k + n[0] * lift, y = H[1] + axis[1] * i + side[1] * k + n[1] * lift, z = H[2] + axis[2] * i + side[2] * k + n[2] * lift;
                double wx = round(x), wy = round(y);
                if (clipWeapon && wy < 0) return;
                var idx = (OY - wy) * BW + (OX + wx);
                if (idx < 0 || idx >= BW * BH) return;
                curFrameIndex = -1;
                plot((int)idx, z + 0.05, 2, part, 2, c);
            }

            public double[] at(double i, double k) => V(H[0] + axis[0] * i + side[0] * k, H[1] + axis[1] * i + side[1] * k, H[2] + axis[2] * i + side[2] * k);
        }

        private static Grip along(double[] H, double[] axis, double[] side, int part) => new Grip(H, axis, side, part);

        private static readonly Dictionary<string, int> STEEL = makeSteel();

        private static Dictionary<string, int> makeSteel()
        {
            var src = new[]
            {
                "hi", "#ffffff", "a", "#e8edf6", "b", "#a4afc6", "d", "#68748f", "gold", "#ffd84a", "goldD", "#b8862a", "grip", "#7a3a2a", "gripD", "#4a2018",
                "wood", "#8a5a32", "woodD", "#5a3820", "dark", "#3a3448", "darkD", "#262033", "olive", "#58663f", "oliveA", "#7d8c58", "oliveD", "#3a4529",
            };
            var o = new Dictionary<string, int>();
            for (var i = 0; i < src.Length; i += 2) o[src[i]] = hex(src[i + 1]);
            return o;
        }

        private static readonly int Shi = STEEL["hi"], Sa = STEEL["a"], Sb = STEEL["b"], Sd = STEEL["d"], Sgold = STEEL["gold"], SgoldD = STEEL["goldD"], Sgrip = STEEL["grip"], SgripD = STEEL["gripD"];
        private static readonly int Swood = STEEL["wood"], SwoodD = STEEL["woodD"], Sdark = STEEL["dark"], SdarkD = STEEL["darkD"], Solive = STEEL["olive"], SoliveA = STEEL["oliveA"], SoliveD = STEEL["oliveD"];

        private static void blade(Grip T, double from, double length, double w)
        {
            for (var i = from; i <= from + length + 0.01; i += 0.4)
            {
                double r = i - from, wd = r > length - 5 ? Math.Max(0, ((length - r) / 5) * w) : w;
                for (var k = -wd; k <= wd + 0.01; k += 0.4) T.put(i, k, k < -w * 0.4 ? Shi : k > w * 0.4 ? Sd : Sa);
            }
        }

        private static void haft(Grip T, double from, double to, int a, int d, double r = 0.8)
        {
            for (var i = from; i <= to; i += 0.4)
                for (var k = -r; k <= r + 0.01; k += 0.4) T.put(i, k, k > 0.1 ? d : a);
        }

        // the fist is at i = 0; `two` is where the other hand goes; `across`: the handle lies across the weapon's length
        public static readonly Dictionary<string, Weapon> WEAPONS = new Dictionary<string, Weapon>
        {
            ["sword"] = new Weapon
            {
                two = -4.4,
                draw = (T, q, off) =>
                {
                    var end = q.flag("two") ? -6.5 : -2.6;
                    haft(T, end, 2.2, Sgrip, SgripD);
                    for (var k = -1.4; k <= 1.4; k += 0.4) T.put(end - 0.4, k, Sgold);
                    for (var k = -4.6; k <= 4.6; k += 0.4)
                    {
                        T.put(2.6, k, Math.Abs(k) > 3.8 ? SgoldD : Sgold);
                        T.put(3, k, SgoldD);
                    }
                    blade(T, 3.2, 25, 2.2);
                },
            },
            ["greatsword"] = new Weapon
            {
                two = -4.8,
                draw = (T, q, off) =>
                {
                    haft(T, -7.2, 2.2, Sgrip, SgripD);
                    for (var k = -1.8; k <= 1.8; k += 0.4) T.put(-7.6, k, Sgold);
                    for (var k = -6.6; k <= 6.6; k += 0.4)
                    {
                        T.put(2.6, k, Math.Abs(k) > 5.6 ? SgoldD : Sgold);
                        T.put(3, k, SgoldD);
                    }
                    blade(T, 3.2, 31, 3);
                    for (double i = 4; i <= 28; i += 0.4) T.put(i, 0, Sb);
                },
            },
            ["dagger"] = new Weapon
            {
                draw = (T, q, off) =>
                {
                    haft(T, -2.4, 1.8, Sgrip, SgripD);
                    for (var k = -2.6; k <= 2.6; k += 0.4) T.put(2.2, k, SgoldD);
                    blade(T, 2.6, 10, 1.3);
                },
            },
            ["spear"] = new Weapon
            {
                two = -12,
                draw = (T, q, off) =>
                {
                    haft(T, -18, 36, Swood, SwoodD, 0.5);
                    blade(T, 36, 11, 2);
                    for (var k = -2.4; k <= 2.4; k += 0.4) T.put(36, k, SgoldD);
                },
            },
            ["hammer"] = new Weapon
            {
                two = -7,
                draw = (T, q, off) =>
                {
                    foreach (var lift in new[] { -0.8, 0, 0.8 })
                        for (double i = -10; i <= 18; i += 0.4)
                            for (var k = -0.8; k <= 0.81; k += 0.4) T.put(i, k, k > 0.1 ? SwoodD : Swood, lift);
                    // the head is a block: its two faces, and the steel between them
                    for (double i = 18; i <= 28; i += 0.4)
                        for (double k = -9; k <= 9; k += 0.4)
                        {
                            var face = Math.Abs(k) > 7.4 ? (k < 0 ? Sa : Sd) : i < 20 ? Shi : i > 26.4 ? Sd : Math.Abs(k) < 2 ? Sgold : Sb;
                            T.put(i, k, face, 4.5);
                            T.put(i, k, face, -4.5);
                            if (i < 18.4 || i > 27.6 || Math.Abs(k) > 8.6)
                                for (double l = -4; l <= 4; l += 0.4) T.put(i, k, k < 0 ? Sa : i > 27.6 ? Sd : Sb, l);
                        }
                },
            },
            ["scythe"] = new Weapon
            {
                two = -11,
                draw = (T, q, off) =>
                {
                    haft(T, -16, 31, Sdark, SdarkD, 0.5);
                    for (double j = 0; j <= 28; j += 0.4)
                    {
                        double u = j / 28, w = 3.2 * (1 - u) + 0.3, b = 31.5 - u * u * 12;
                        for (var k = -w; k <= w; k += 0.4) T.put(b + k, j + 0.8, k > w * 0.3 ? Shi : k < -w * 0.4 ? Sd : Sb);
                    }
                },
            },
            ["claw"] = new Weapon
            {
                draw = (T, q, off) =>
                {
                    foreach (var q0 in new[] { -2.4, 0, 2.4 })
                        for (double i = 2; i <= 9.5; i += 0.4)
                        {
                            double u = (i - 2) / 7.5, k = q0 + u * u * 1.8;
                            T.put(i, k, u > 0.55 ? Shi : Sa);
                            if (u < 0.6) T.put(i, k + 0.8, Sd);
                        }
                },
            },
            ["bow"] = new Weapon
            {
                across = true,
                draw = (T, q, off) =>
                {
                    for (double u = -1; u <= 1.001; u += 0.025)
                    {
                        double k = u * 17, i = 6 * (1 - u * u) - 1;
                        T.put(i, k, Math.Abs(u) > 0.85 ? SgoldD : Swood);
                        T.put(i + 0.8, k, SwoodD);
                    }
                    double[] tipA = T.at(-1, -17), tipB = T.at(-1, 17), mid = q.flag("pull") ? off : T.at(-1, 0);
                    void line(double[] A, double[] B, int? c = null)
                    {
                        var n = Math.Max(2, Math.Ceiling(len(sub(B, A)) / 0.4));
                        var Z = Sa;
                        for (double k = 0; k <= n; k++)
                        {
                            var P = add(A, mul(sub(B, A), k / n));
                            double wx = round(P[0]), wy = round(P[1]);
                            var idx = (OY - wy) * BW + (OX + wx);
                            curFrameIndex = -1;
                            plot((int)idx, P[2] + 0.05, 2, Pweapon, 2, c ?? Z);
                        }
                    }
                    line(tipA, mid);
                    line(tipB, mid);
                    if (q.flag("nocked"))
                    {
                        double[] nock = mid, tip = T.at(13, 0);
                        line(nock, tip, Swood);
                        for (double i = 9; i <= 13; i += 0.4)
                            for (var k = -(13 - i) * 0.45; k <= (13 - i) * 0.45; k += 0.4) T.put(i, k, Shi);
                    }
                },
            },
            ["pistol"] = new Weapon
            {
                across = true,
                draw = (T, q, off) =>
                {
                    for (double i = -1; i <= 9.5; i += 0.4)
                        for (var k = -4.2; k <= -2.4; k += 0.4) T.put(i, k, k < -3.6 ? Sa : k > -2.9 ? Sd : Sb);
                    for (var i = -1.2; i <= 1.2; i += 0.4)
                        for (var k = -2.4; k <= 2.4; k += 0.4) T.put(i, k, SgripD);
                    T.put(9, -4.6, Shi);
                },
            },
            ["launcher"] = new Weapon
            {
                two = -9,
                draw = (T, q, off) =>
                {
                    for (double i = -14; i <= 22; i += 0.4)
                        for (double k = -6; k <= -1; k += 0.4) T.put(i, k, k < -4.8 ? SoliveA : k > -2.2 ? SoliveD : Math.Abs(i - 3) < 1.4 ? Sgold : Solive);
                    for (var k = -6.8; k <= -0.2; k += 0.4)
                    {
                        T.put(22.4, k, Sb);
                        T.put(-14.4, k, Sd);
                    }
                },
            },
            ["handle"] = new Weapon
            {
                draw = (T, q, off) =>
                {
                    haft(T, -2.6, 6, Sgrip, SgripD);
                    for (var k = -1.6; k <= 1.6; k += 0.4)
                    {
                        T.put(-3, k, Sgold);
                        T.put(6.4, k, Sgold);
                    }
                },
            },
        };

        // ---- flat tones, seams, and one clean ink line
        private static readonly int[] DIRS4 = { -1, 1, -BW, BW }, DIRS2 = { 1, BW };

        private static int dim(int part) => part >= PupperF && part <= PhandF ? 1 : part >= PthighF && part <= PfootF ? 1 : 0;

        private static int toneOf(double v, int part)
        {
            var t = v > 0.8 ? 0 : v > 0.42 ? 1 : v > 0.08 ? 2 : 3;
            t = Math.Min(3, t + dim(part));
            return t;
        }

        // Part[j] for any j: JS reads past the end as undefined, which equals no part number and isn't 0
        private static int partAt(int j) => (uint)j < N ? Part[j] : -1;

        private static Posed finish(Solved S, Dictionary<string, RFrame> restFrames)
        {
            foreach (var i in touched) Tones[i] = toneOf(Tone[i], Part[i]);
            // a lone pixel of a tone, with no neighbour like it on the same part, takes its neighbours' tone
            var votes = new int[4];
            foreach (var i in touched)
            {
                if (Mat[i] == 2) continue;
                var t = Tones[i];
                votes[0] = votes[1] = votes[2] = votes[3] = 0;
                var same = false;
                foreach (var d in DIRS4)
                {
                    var j = i + d;
                    if (partAt(j) != Part[i]) continue;
                    var u = Tones[j];
                    votes[u]++;
                    if (u == t) same = true;
                }
                if (!same && (votes[0] > 0 || votes[1] > 0 || votes[2] > 0 || votes[3] > 0))
                {
                    var mx = Math.Max(Math.Max(votes[0], votes[1]), Math.Max(votes[2], votes[3]));
                    Tones[i] = Array.IndexOf(votes, mx);
                }
            }
            foreach (var i in touched)
            {
                if (Mat[i] == 2) continue;
                Col[i] = (Mat[i] == 1 ? CORE : SHELL)[Tones[i]];
            }
            // where two parts meet: a soft seam if they touch, ink if one stands in front of the other
            var marked = new List<int>();
            foreach (var i in touched)
            {
                foreach (var d in DIRS2)
                {
                    var j = i + d;
                    var pj = partAt(j);
                    if (pj == 0 || pj == Part[i]) continue;
                    // past the end: JS marks j, which writes nothing
                    if (pj < 0) continue;
                    var far = Zb[i] < Zb[j] ? i : j;
                    double dz = Math.Abs(Zb[i] - Zb[j]);
                    var steel = Mat[i] == 2 || Mat[j] == 2;
                    if (Mat[far] == 2 && dz < 1) continue;
                    var ink = steel || dz > 2.2;
                    if (Marks[far] == 0) marked.Add(far);
                    if (ink) Marks[far] = INK_;
                    else if (Marks[far] == 0) Marks[far] = SEAM;
                }
            }
            foreach (var i in marked)
            {
                Col[i] = Marks[i];
                Marks[i] = 0;
            }
            // the mark on his chest, when it's facing us
            var B = S.B;
            var chestAt = add(B["chest"].t, mv(B["chest"].R, V(3, 1.6, -1.8)));
            if (mv(B["chest"].R, V(1, 0, 0))[2] > 0.15)
            {
                var i = (int)((OY - round(chestAt[1])) * BW + (OX + round(chestAt[0])));
                if (partAt(i) == Pchest) Col[i] = MARK;
            }
            // the outline, and everything into a small list of pixels
            var list = touched.ToArray();
            var ringKeys = new List<int>();
            var ringOf = new Dictionary<int, int>();
            foreach (var i in list)
                foreach (var d in DIRS4)
                {
                    var j = i + d;
                    if (partAt(j) == 0 && !ringOf.ContainsKey(j))
                    {
                        ringOf[j] = i;
                        ringKeys.Add(j);
                    }
                }
            var n = list.Length + ringKeys.Count;
            var o = new Posed { n = n, xs = new short[n], ys = new short[n], color = new int[n], src = new short[n], ink = new byte[n] };
            int srcFor(int i)
            {
                int f = Fr[i];
                if (f < 0 || restFrames == null) return -1;
                var name = FRAME_IDS[f];
                RFrame A = B[name], R0 = restFrames[name];
                double wx = (i % BW) - OX, wy = OY - (i / BW);
                var P = V(wx, wy, Zb[i]);
                var lp = tv(A.R, sub(P, A.t));
                var rp = add(R0.t, mv(R0.R, lp));
                double c = round(rp[0]) + 12, r = 38 - round(rp[1]);
                return c < 0 || r < 0 || c >= W0 || r >= H0 ? -1 : (int)(r * W0 + c);
            }
            var k = 0;
            double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9;
            void push(int i, int c, int s, bool isInk)
            {
                int x = (i % BW) - OX, y = (i / BW) - OY;
                o.xs[k] = (short)x; o.ys[k] = (short)y; o.color[k] = c; o.src[k] = (short)s; o.ink[k] = (byte)(isInk ? 1 : 0);
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
                k++;
            }
            foreach (var i in list) push(i, Col[i], srcFor(i), Col[i] == INK_);
            foreach (var j in ringKeys) push(j, INK_, srcFor(ringOf[j]), true);
            double zs = 0;
            foreach (var i in list) zs += Zb[i];
            o.x0 = x0; o.y0 = y0; o.x1 = x1; o.y1 = y1; o.z = list.Length > 0 ? zs / list.Length : 0;
            foreach (var i in list) Part[i] = 0;
            touched.Clear();
            return o;
        }

        private static void turnAll(Solved S, double a)
        {
            // the whole figure turned about the vertical through the feet
            var R = rotY(-a);
            double[] P(double[] v) => mv(R, v);
            foreach (var f in S.B.Values)
            {
                f.t = P(f.t);
                f.R = mm(R, f.R);
            }
            foreach (var A in new[] { S.armN, S.armF, S.legN, S.legF })
            {
                A.joint = P(A.joint);
                A.end = P(A.end);
            }
            S.sN = P(S.sN); S.sF = P(S.sF); S.hipN = P(S.hipN); S.hipF = P(S.hipF);
            S.axis = P(S.axis); S.side = P(S.side);
        }

        private static double wholeOf(Pose q) => q.num("yaw", 0) + (q.isNum("face") && q.num("face") == -1 ? Math.PI : 0);

        private static Posed render(Pose pose)
        {
            var S = solve(pose);
            var q = S.q;
            var whole = wholeOf(q);
            if (truthy(whole)) turnAll(S, whole);
            var air = q.num("y", 0) < -0.5;
            clipBody = !air;
            clipWeapon = !air;
            drawBody(S);
            clipBody = false;
            if (S.W != null) S.W.draw(along(S.armN.end, S.axis, S.side, Pweapon), q, S.armF.end);
            if (S.OW != null)
            {
                var sb = q.num("sb", Math.PI);
                double[] ax = V(cos(sb), -sin(sb), 0), sd = V(-sin(sb), -cos(sb), 0);
                if (truthy(whole))
                {
                    var R = rotY(-whole);
                    ax = mv(R, ax);
                    sd = mv(R, sd);
                }
                S.OW.draw(along(S.armF.end, ax, sd, PoffWeapon), q, S.armF.end);
            }
            clipWeapon = false;
            return finish(S, REST_FRAMES);
        }

        private static readonly Dictionary<string, RFrame> REST_FRAMES = solve(new Pose()).B;

        // The quantized pose cache and the depth buffers belong to the same rendering path.
        private static readonly object RenderLock = new object();
        private static readonly Dictionary<string, Posed> CACHE = new Dictionary<string, Posed>();

        /// <summary>Forget every cached render (the JS cache lives as long as its process).</summary>
        public static void clearCache()
        {
            lock (RenderLock) CACHE.Clear();
        }

        // String(n) for the whole numbers Math.round gives
        private static string jsNum(double v)
        {
            if (double.IsNaN(v)) return "NaN";
            if (double.IsInfinity(v)) return v > 0 ? "Infinity" : "-Infinity";
            if (v == 0) return "0";
            return Math.Abs(v) < 1e21 ? ((long)v).ToString(CultureInfo.InvariantCulture) : v.ToString("R", CultureInfo.InvariantCulture);
        }

        private static readonly List<string> keyScratch = new List<string>();

        private static string keyOf(Pose p)
        {
            var s = p.num("y", 0) < -0.5 ? "air," : "";
            keyScratch.Clear();
            keyScratch.AddRange(p.Keys);
            keyScratch.Sort(string.CompareOrdinal);
            foreach (var k in keyScratch)
            {
                var v = p[k];
                if (v == null || k == "x" || k == "y" || k == "ghost") continue;
                string vs = v switch
                {
                    double d => jsNum(k == "sa" || k == "sb" || k == "wl" || k == "yaw" || k == "turn" ? round(d * 20) : round(d)),
                    bool b => b ? "true" : "false",
                    _ => v.ToString(),
                };
                s += k + vs + ",";
            }
            return s;
        }

        /// <summary>How far short of where the pose wants them the hands fall, in px: arms don't stretch.</summary>
        public static double shortfall(Pose pose)
        {
            var S = solve(pose);
            var q = S.q;
            var near = len(sub(S.armN.end, V(q.num("fx"), -q.num("fy"), S.armN.end[2])));
            var far = q.flag("two") ? 0 : len(sub(S.armF.end, V(q.num("bx"), -q.num("by"), S.armF.end[2])));
            return Math.Max(near, far);
        }

        /// <summary>The pixels of a pose: { n, xs, ys, color, src, ink, x0, y0, x1, y1 }, in local space with the feet at (0, 0).</summary>
        public static Posed posed(Pose pose)
        {
            lock (RenderLock)
            {
                var key = keyOf(pose);
                if (!CACHE.TryGetValue(key, out var r))
                {
                    if (CACHE.Count > 6000) CACHE.Clear();
                    CACHE[key] = r = render(pose);
                }
                return r;
            }
        }

        /// <summary>
        /// The skeleton of a pose, in the same local space as posed(): x right, y down, feet at (0, 0), z toward the viewer, whole
        /// figure turned by its yaw. The handles are what a pose moves (hands and feet); everything else is solved from them.
        /// </summary>
        public static Skeleton skeleton(Pose pose)
        {
            var S = solve(pose);
            var q = S.q;
            var whole = wholeOf(q);
            if (truthy(whole)) turnAll(S, whole);
            var B = S.B;
            double[] at(RFrame f, double[] v) => add(f.t, mv(f.R, v));
            var J = new (string, double[])[]
            {
                ("pelvis", B["pelvis"].t), ("waist", B["waist"].t), ("chest", B["chest"].t), ("neck", B["neck"].t), ("head", B["head"].t), ("crown", at(B["head"], V(0, 3.3, 0))),
                ("shoulderN", S.sN), ("elbowN", S.armN.joint), ("handN", S.armN.end), ("shoulderF", S.sF), ("elbowF", S.armF.joint), ("handF", S.armF.end),
                ("hipN", S.hipN), ("kneeN", S.legN.joint), ("ankleN", S.legN.end), ("toeN", at(B["footN"], V(4.6, -1.1, 0))), ("hipF", S.hipF), ("kneeF", S.legF.joint), ("ankleF", S.legF.end), ("toeF", at(B["footF"], V(4.6, -1.1, 0))),
            };
            var joints = new Dictionary<string, double[]>();
            foreach (var (k, v) in J) joints[k] = V(v[0], -v[1], v[2]);
            var bones = new[]
            {
                new[] { "pelvis", "waist" }, new[] { "waist", "chest" }, new[] { "chest", "neck" }, new[] { "neck", "head" }, new[] { "head", "crown" }, new[] { "chest", "shoulderN" }, new[] { "shoulderN", "elbowN" },
                new[] { "elbowN", "handN" }, new[] { "chest", "shoulderF" }, new[] { "shoulderF", "elbowF" }, new[] { "elbowF", "handF" }, new[] { "pelvis", "hipN" }, new[] { "hipN", "kneeN" }, new[] { "kneeN", "ankleN" },
                new[] { "ankleN", "toeN" }, new[] { "pelvis", "hipF" }, new[] { "hipF", "kneeF" }, new[] { "kneeF", "ankleF" }, new[] { "ankleF", "toeF" },
            };
            return new Skeleton { joints = joints, bones = bones, handles = new[] { "handN", "handF", "ankleN", "ankleF" } };
        }

        /// <summary>The figure taken apart: each part drawn alone, with its own outline, and where its middle is. For exploded views.</summary>
        public static List<PosedPart> posedParts(Pose pose)
        {
            var o = new List<PosedPart>();
            foreach (var (name, part) in PARTS)
            {
                Posed r;
                lock (RenderLock)
                {
                    onlyPart = part;
                    try { r = render(pose); }
                    finally { onlyPart = 0; }
                }
                if (r.n == 0) continue;
                double cx = 0, cy = 0;
                for (var i = 0; i < r.n; i++)
                {
                    cx += r.xs[i];
                    cy += r.ys[i];
                }
                o.Add(new PosedPart { name = name, part = part, n = r.n, xs = r.xs, ys = r.ys, color = r.color, cx = cx / r.n, cy = cy / r.n, z = r.z });
            }
            return o;
        }
    }

    public static partial class Px
    {
        public static Pose STAND => Rig.STAND;
        public static Posed posed(Pose pose) => Rig.posed(pose);
        public static Skeleton skeleton(Pose pose) => Rig.skeleton(pose);
        public static List<PosedPart> posedParts(Pose pose) => Rig.posedParts(pose);
    }
}
