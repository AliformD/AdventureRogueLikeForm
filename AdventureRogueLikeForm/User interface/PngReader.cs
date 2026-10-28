using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace AdventureRogueLikeForm
{
    /// <summary>
    /// Reads the game's own PNG pictures (8-bit RGB or RGBA, the kind tools/make_ui_art.js writes)
    /// without going through Windows' picture decoders. Those are missing on some setups (Wine, for one),
    /// and this way the skin art always loads. Returns null for any PNG it doesn't understand.
    /// </summary>
    internal static class PngReader
    {
        public static Bitmap? Read(byte[] data)
        {
            try { return Decode(data); }
            catch (Exception) { return null; }
        }

        private static Bitmap? Decode(byte[] d)
        {
            // Every PNG starts with the same 8 bytes, then "chunks": length, type, data, checksum.
            if (d.Length < 33 || d[1] != 'P' || d[2] != 'N' || d[3] != 'G') return null;
            int pos = 8, width = 0, height = 0, channels = 0;
            using var packed = new MemoryStream();
            while (pos + 8 <= d.Length)
            {
                int len = (d[pos] << 24) | (d[pos + 1] << 16) | (d[pos + 2] << 8) | d[pos + 3];
                string type = System.Text.Encoding.ASCII.GetString(d, pos + 4, 4);
                int start = pos + 8;
                if (type == "IHDR")
                {
                    width = (d[start] << 24) | (d[start + 1] << 16) | (d[start + 2] << 8) | d[start + 3];
                    height = (d[start + 4] << 24) | (d[start + 5] << 16) | (d[start + 6] << 8) | d[start + 7];
                    int bitDepth = d[start + 8], colorType = d[start + 9], interlace = d[start + 12];
                    if (bitDepth != 8 || interlace != 0) return null;
                    channels = colorType switch { 2 => 3, 6 => 4, _ => 0 };
                    if (channels == 0) return null;
                }
                else if (type == "IDAT") packed.Write(d, start, len);
                else if (type == "IEND") break;
                pos = start + len + 4;
            }
            if (width <= 0 || height <= 0) return null;

            packed.Position = 0;
            int stride = width * channels;
            var raw = new byte[(stride + 1) * height];
            using (var z = new ZLibStream(packed, CompressionMode.Decompress))
            {
                int read = 0, n;
                while (read < raw.Length && (n = z.Read(raw, read, raw.Length - read)) > 0) read += n;
                if (read < raw.Length) return null;
            }

            // Each row starts with a "filter" byte saying how it was predicted from the row above; undo it.
            var pixels = new byte[stride * height];
            for (int y = 0; y < height; y++)
            {
                int filter = raw[y * (stride + 1)];
                int src = y * (stride + 1) + 1, dst = y * stride;
                for (int x = 0; x < stride; x++)
                {
                    int a = x >= channels ? pixels[dst + x - channels] : 0;
                    int b = y > 0 ? pixels[dst - stride + x] : 0;
                    int c = x >= channels && y > 0 ? pixels[dst - stride + x - channels] : 0;
                    int v = raw[src + x];
                    v += filter switch
                    {
                        1 => a,
                        2 => b,
                        3 => (a + b) / 2,
                        4 => Paeth(a, b, c),
                        _ => 0,
                    };
                    pixels[dst + x] = (byte)v;
                }
            }

            // Windows wants blue, green, red, alpha.
            var bgra = new byte[width * height * 4];
            for (int i = 0, j = 0; i < pixels.Length; i += channels, j += 4)
            {
                bgra[j] = pixels[i + 2];
                bgra[j + 1] = pixels[i + 1];
                bgra[j + 2] = pixels[i];
                bgra[j + 3] = channels == 4 ? pixels[i + 3] : (byte)255;
            }
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var bits = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < height; y++)
                Marshal.Copy(bgra, y * width * 4, bits.Scan0 + y * bits.Stride, width * 4);
            bmp.UnlockBits(bits);
            return bmp;
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
    }
}
