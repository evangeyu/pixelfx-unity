// A small PNG codec for RGBA8 images, without UnityEngine, so golden images can be written and read anywhere (Unity, the
// dotnet harness). Writes 8-bit RGBA, non-interlaced, one filter per row (the one with the smallest sum, as libpng does);
// reads any 8-bit RGBA or RGB non-interlaced PNG (what this writes and what Unity's EncodeToPNG writes).
// new in C#, not in pixelfx
using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PixelFx
{
    public static class Png
    {
        private static readonly byte[] SIGNATURE = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly uint[] CrcTable = makeCrcTable();

        private static uint[] makeCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < table.Length; n++)
            {
                var k = n;
                for (var i = 0; i < 8; i++) k = (k & 1) != 0 ? 0xedb88320 ^ (k >> 1) : k >> 1;
                table[n] = k;
            }
            return table;
        }

        private static uint crc(byte[] b, int off, int len, uint c = 0xffffffff)
        {
            for (var i = off; i < off + len; i++) c = CrcTable[(c ^ b[i]) & 0xff] ^ (c >> 8);
            return c;
        }

        private static uint adler(byte[] b)
        {
            uint a = 1, s = 0;
            foreach (var x in b)
            {
                a = (a + x) % 65521;
                s = (s + a) % 65521;
            }
            return (s << 16) | a;
        }

        private static void be32(Stream s, uint v)
        {
            s.WriteByte((byte)(v >> 24));
            s.WriteByte((byte)(v >> 16));
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)v);
        }

        private static void chunk(Stream s, string type, byte[] data)
        {
            be32(s, (uint)data.Length);
            var all = new byte[4 + data.Length];
            Encoding.ASCII.GetBytes(type, 0, 4, all, 0);
            Buffer.BlockCopy(data, 0, all, 4, data.Length);
            s.Write(all, 0, all.Length);
            be32(s, crc(all, 0, all.Length) ^ 0xffffffff);
        }

        private static int paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        /// <summary>RGBA bytes, top row first, as a PNG file.</summary>
        public static byte[] encode(int w, int h, byte[] rgba)
        {
            if (rgba.Length != w * h * 4) throw new ArgumentException($"{rgba.Length} bytes for a {w}x{h} RGBA image");
            int row = w * 4;
            var raw = new byte[(row + 1) * h];
            var cand = new byte[row];
            var best = new byte[row];
            for (var y = 0; y < h; y++)
            {
                int cur = y * row, prev = cur - row;
                long bestSum = long.MaxValue;
                var bestF = 0;
                for (var f = 0; f < 5; f++)
                {
                    long sum = 0;
                    for (var i = 0; i < row; i++)
                    {
                        int x = rgba[cur + i], a = i >= 4 ? rgba[cur + i - 4] : 0, b = y > 0 ? rgba[prev + i] : 0, c = i >= 4 && y > 0 ? rgba[prev + i - 4] : 0;
                        var v = f switch { 0 => x, 1 => x - a, 2 => x - b, 3 => x - ((a + b) >> 1), _ => x - paeth(a, b, c) };
                        cand[i] = (byte)v;
                        sum += (sbyte)cand[i] < 0 ? -(sbyte)cand[i] : cand[i];
                    }
                    if (sum < bestSum)
                    {
                        bestSum = sum;
                        bestF = f;
                        Buffer.BlockCopy(cand, 0, best, 0, row);
                    }
                }
                raw[y * (row + 1)] = (byte)bestF;
                Buffer.BlockCopy(best, 0, raw, y * (row + 1) + 1, row);
            }
            byte[] deflated;
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, true)) ds.Write(raw, 0, raw.Length);
                deflated = ms.ToArray();
            }
            var z = new byte[deflated.Length + 6];
            z[0] = 0x78;
            z[1] = 0xda;
            Buffer.BlockCopy(deflated, 0, z, 2, deflated.Length);
            var ad = adler(raw);
            z[z.Length - 4] = (byte)(ad >> 24);
            z[z.Length - 3] = (byte)(ad >> 16);
            z[z.Length - 2] = (byte)(ad >> 8);
            z[z.Length - 1] = (byte)ad;
            using (var o = new MemoryStream())
            {
                o.Write(SIGNATURE, 0, SIGNATURE.Length);
                var ihdr = new byte[13];
                ihdr[0] = (byte)(w >> 24); ihdr[1] = (byte)(w >> 16); ihdr[2] = (byte)(w >> 8); ihdr[3] = (byte)w;
                ihdr[4] = (byte)(h >> 24); ihdr[5] = (byte)(h >> 16); ihdr[6] = (byte)(h >> 8); ihdr[7] = (byte)h;
                ihdr[8] = 8;
                ihdr[9] = 6;
                chunk(o, "IHDR", ihdr);
                chunk(o, "IDAT", z);
                chunk(o, "IEND", new byte[0]);
                return o.ToArray();
            }
        }

        private static int rd32(byte[] b, int i) => (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3];

        /// <summary>A PNG file as RGBA bytes, top row first.</summary>
        public static (int w, int h, byte[] rgba) decode(byte[] png)
        {
            for (var i = 0; i < 8; i++)
                if (png.Length < 8 || png[i] != SIGNATURE[i]) throw new InvalidDataException("not a PNG");
            int w = 0, h = 0, bpp = 0;
            var idat = new MemoryStream();
            for (var p = 8; p + 8 <= png.Length;)
            {
                int len = rd32(png, p);
                var type = Encoding.ASCII.GetString(png, p + 4, 4);
                if (type == "IHDR")
                {
                    w = rd32(png, p + 8);
                    h = rd32(png, p + 12);
                    int depth = png[p + 16], ct = png[p + 17], interlace = png[p + 20];
                    if (depth != 8 || (ct != 6 && ct != 2) || interlace != 0) throw new InvalidDataException($"unsupported PNG (depth {depth}, color type {ct}, interlace {interlace})");
                    bpp = ct == 6 ? 4 : 3;
                }
                else if (type == "IDAT") idat.Write(png, p + 8, len);
                else if (type == "IEND") break;
                p += 12 + len;
            }
            var z = idat.ToArray();
            int row = w * bpp;
            var raw = new byte[(row + 1) * h];
            using (var ds = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress))
            {
                var got = 0;
                while (got < raw.Length)
                {
                    var n = ds.Read(raw, got, raw.Length - got);
                    if (n <= 0) throw new InvalidDataException("PNG data ends early");
                    got += n;
                }
            }
            var px = new byte[row * h];
            for (var y = 0; y < h; y++)
            {
                int f = raw[y * (row + 1)], src = y * (row + 1) + 1, cur = y * row, prev = cur - row;
                for (var i = 0; i < row; i++)
                {
                    int x = raw[src + i], a = i >= bpp ? px[cur + i - bpp] : 0, b = y > 0 ? px[prev + i] : 0, c = i >= bpp && y > 0 ? px[prev + i - bpp] : 0;
                    px[cur + i] = (byte)(f switch { 0 => x, 1 => x + a, 2 => x + b, 3 => x + ((a + b) >> 1), 4 => x + paeth(a, b, c), _ => throw new InvalidDataException($"PNG filter {f}") });
                }
            }
            if (bpp == 4) return (w, h, px);
            var rgba = new byte[w * h * 4];
            for (int i = 0, j = 0; i < w * h; i++, j += 3)
            {
                rgba[i * 4] = px[j];
                rgba[i * 4 + 1] = px[j + 1];
                rgba[i * 4 + 2] = px[j + 2];
                rgba[i * 4 + 3] = 255;
            }
            return (w, h, rgba);
        }
    }
}
