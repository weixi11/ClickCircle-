using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ClickCircle
{
    /// <summary>
    /// 区域识别前的清理候选：把渲染图缩小一半、灰度阈值化，再用一次 3x3 开运算去掉
    /// 细线条（符号圆、引线、直径线），保留较粗的文字笔画。原图始终是第一候选，
    /// 只有清理图识别得分明显更高时才会采用它（选择逻辑在 ocr-helper.ps1）。
    /// </summary>
    public static class OcrImageCleaner
    {
        /// <summary>清理图相对原渲染图的缩放比例。</summary>
        public const double ScaleFactor = 0.5;
        /// <summary>灰度阈值：比它暗的像素算墨迹。</summary>
        public const int Threshold = 160;

        public static Bitmap Prepare(Bitmap source)
        {
            if (source == null) throw new ArgumentNullException("source");
            int width = Math.Max(1, (int)Math.Round(source.Width * ScaleFactor));
            int height = Math.Max(1, (int)Math.Round(source.Height * ScaleFactor));
            using (Bitmap scaled = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(scaled))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, width, height));
                }
                return Deskew(scaled);
            }
        }

        /// <summary>阈值化 + 3x3 开运算（先腐蚀后膨胀）：宽于 2 像素的笔画保留，细线消失。</summary>
        private static Bitmap Deskew(Bitmap scaled)
        {
            int width = scaled.Width, height = scaled.Height;
            byte[] ink = new byte[width * height];
            BitmapData data = scaled.LockBits(new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(data.Stride);
                byte[] pixels = new byte[stride * height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                for (int y = 0; y < height; ++y)
                {
                    int row = y * stride;
                    for (int x = 0; x < width; ++x)
                    {
                        int offset = row + x * 3;
                        int gray = (pixels[offset] * 114 + pixels[offset + 1] * 587 +
                            pixels[offset + 2] * 299) / 1000;
                        if (gray < Threshold) ink[y * width + x] = 1;
                    }
                }
            }
            finally { scaled.UnlockBits(data); }

            byte[] eroded = new byte[width * height];
            byte[] opened = new byte[width * height];
            for (int y = 0; y < height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    bool all = true;
                    for (int dy = -1; dy <= 1 && all; ++dy)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= height) { all = false; break; }
                        for (int dx = -1; dx <= 1; ++dx)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= width || ink[ny * width + nx] == 0) { all = false; break; }
                        }
                    }
                    if (all) eroded[y * width + x] = 1;
                }
            }
            for (int y = 0; y < height; ++y)
            {
                for (int x = 0; x < width; ++x)
                {
                    bool any = false;
                    for (int dy = -1; dy <= 1 && !any; ++dy)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= height) continue;
                        for (int dx = -1; dx <= 1; ++dx)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= width) continue;
                            if (eroded[ny * width + nx] != 0) { any = true; break; }
                        }
                    }
                    if (any) opened[y * width + x] = 1;
                }
            }

            Bitmap result = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            BitmapData target = result.LockBits(new Rectangle(0, 0, width, height),
                ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(target.Stride);
                byte[] pixels = new byte[stride * height];
                for (int i = 0; i < pixels.Length; ++i) pixels[i] = 255;
                for (int y = 0; y < height; ++y)
                {
                    int row = y * stride;
                    for (int x = 0; x < width; ++x)
                    {
                        if (opened[y * width + x] == 0) continue;
                        int offset = row + x * 3;
                        pixels[offset] = 0;
                        pixels[offset + 1] = 0;
                        pixels[offset + 2] = 0;
                    }
                }
                Marshal.Copy(pixels, 0, target.Scan0, pixels.Length);
            }
            finally { result.UnlockBits(target); }
            return result;
        }
    }
}
