// NOT ORIGINAL (Apple TV): DXT1/3/5 texels as A8R8G8B8, every mip and face, for a GPU without block-compressed formats (Apple
// GPUs before the A17 Pro: MTLDevice.supportsBCTextureCompression is NO). The block layout and the rounding are those of the
// decoder UEHp3FrameHost.Bgra uses for the font pages. Pixels only: nothing here reads or writes game state.
using System;
using HP1.Core;
using HP1.UEScript.Render;

namespace HPEngine.Hp3
{
    static class DxtDecode
    {
        public static UE2TextureImage ToBgra(UE2TextureImage img)
        {
            int f = img.D3DFormat;
            if (f != UE2TextureData.D3DFMT_DXT1 && f != UE2TextureData.D3DFMT_DXT3 && f != UE2TextureData.D3DFMT_DXT5) return img;
            int levels = img.Mips.Length / img.Faces;
            var mips = new byte[img.Mips.Length][];
            for (int i = 0; i < mips.Length; i++)
                mips[i] = Mip(f, img.Mips[i], Math.Max(1, img.Width >> i % levels), Math.Max(1, img.Height >> i % levels));
            return new UE2TextureImage { D3DFormat = UE2TextureData.D3DFMT_A8R8G8B8, Width = img.Width, Height = img.Height, Mips = mips, Faces = img.Faces, RenderTarget = img.RenderTarget };
        }

        static uint Rgb(int v)
        {
            uint r = (uint)(v >> 11 & 31), g = (uint)(v >> 5 & 63), b = (uint)(v & 31);
            return 0xff000000u | (r << 3 | r >> 2) << 16 | (g << 2 | g >> 4) << 8 | (b << 3 | b >> 2);
        }
        static uint Mix(uint a, uint b, uint wa, uint wb, uint div)
        {
            uint m = 0xff000000u;
            for (int sh = 0; sh < 24; sh += 8) m |= ((a >> sh & 0xff) * wa + (b >> sh & 0xff) * wb) / div << sh;
            return m;
        }

        static byte[] Mip(int f, byte[] d, int w, int h)
        {
            var o = new byte[w * h * 4];
            int bs = f == UE2TextureData.D3DFMT_DXT1 ? 8 : 16, p = 0;
            Span<uint> col = stackalloc uint[4];
            Span<byte> alpha = stackalloc byte[8];
            for (int by = 0; by < (h + 3) / 4; by++)
                for (int bx = 0; bx < (w + 3) / 4; bx++, p += bs)
                {
                    if (p + bs > d.Length) return o;
                    int c = p + bs - 8;
                    int c0 = d[c] | d[c + 1] << 8, c1 = d[c + 2] | d[c + 3] << 8;
                    col[0] = Rgb(c0); col[1] = Rgb(c1);
                    if (bs == 16 || c0 > c1) { col[2] = Mix(col[0], col[1], 2, 1, 3); col[3] = Mix(col[0], col[1], 1, 2, 3); }
                    else { col[2] = Mix(col[0], col[1], 1, 1, 2); col[3] = 0; }   // DXT1's three-colour block: index 3 is transparent black
                    ulong abits = 0;
                    if (f == UE2TextureData.D3DFMT_DXT5)
                    {
                        alpha[0] = d[p]; alpha[1] = d[p + 1];
                        for (int i = 2; i < 8; i++)
                            alpha[i] = alpha[0] > alpha[1] ? (byte)(((8 - i) * alpha[0] + (i - 1) * alpha[1]) / 7)
                                : i < 6 ? (byte)(((6 - i) * alpha[0] + (i - 1) * alpha[1]) / 5) : i == 6 ? (byte)0 : (byte)255;
                        for (int i = 0; i < 6; i++) abits |= (ulong)d[p + 2 + i] << 8 * i;
                    }
                    uint cbits = (uint)(d[c + 4] | d[c + 5] << 8 | d[c + 6] << 16) | (uint)d[c + 7] << 24;
                    for (int t = 0; t < 16; t++)
                    {
                        int x = bx * 4 + (t & 3), y = by * 4 + (t >> 2);
                        if (x >= w || y >= h) continue;
                        uint v = col[(int)(cbits >> 2 * t & 3)];
                        int q = (y * w + x) * 4;
                        o[q] = (byte)v; o[q + 1] = (byte)(v >> 8); o[q + 2] = (byte)(v >> 16);
                        o[q + 3] = f == UE2TextureData.D3DFMT_DXT5 ? alpha[(int)(abits >> 3 * t & 7)]
                            : f == UE2TextureData.D3DFMT_DXT3 ? (byte)((d[p + t / 2] >> 4 * (t & 1) & 15) * 17) : (byte)(v >> 24);
                    }
                }
            return o;
        }
    }
}
