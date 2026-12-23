using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageViewer.Services
{
    // HSV与RGB颜色相互转换的纯函数工具类
    public static class ColorConverter
    {
        public static void RgbToHsv(byte r, byte g, byte b, out double h, out double s, out double v)
        {
            double R = r / 255.0;
            double G = g / 255.0;
            double B = b / 255.0;

            double max = Math.Max(R, Math.Max(G, B));
            double min = Math.Min(R, Math.Min(G, B));
            double delta = max - min;

            v = max; //明度

            if (max == 0)
            {
                s = 0;
                h = 0;
                return;
            }

            s = delta / max;

            if(delta == 0)
            {
                h = 0;
                return;
            }

            //色相
            if (max == R) h = 60 * (((G - B) / delta) % 6);
            else if (max == G) h = 60 * ((B - R) / delta + 2);
            else h = 60 * ((R - G) / delta + 4);

            if (h < 0) h += 360;
        }

        public static void HsvToRgb(double h, double s, double v, out byte r, out byte g, out byte b)
        {
            //防止传入越界值
            h = ((h % 360) + 360) % 360;

            double c = v * s;// 色度
            double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            double m = v - c;

            double R = 0, G = 0, B = 0;
            if (h < 60) { R = c; G = x; B = 0; }
            else if (h < 120) { R = x; G = c; B = 0; }
            else if (h < 180) { R = 0; G = c; B = x; }
            else if (h < 240) { R = 0; G = x; B = c; }
            else if (h < 300) { R = x; G = 0; B = c; }
            else { R = c; G = 0; B = x; }

            r = (byte)Math.Round((R + m) * 255);
            g = (byte)Math.Round((G + m) * 255);
            b = (byte)Math.Round((B + m) * 255);
        }

        //WPF使用
        public static Color HsvToColor(double h, double s, double v)
        {
            HsvToRgb(h, s, v, out byte r, out byte g, out byte b);
            return Color.FromRgb(r, g, b);
        }

        //创建色相环
        public static BitmapSource CreateHueRing(int size)
        {
            int stride = size * 4;
            byte[] pixels = new byte[stride * size];

            double cx = size / 2.0;
            double cy = size / 2.0;
            double outerR = size / 2.0;
            double innerR = outerR * 0.7;

            for(int y = 0; y< size; y++)
            {
                for(int x = 0; x < size; x++)
                {
                    double dx = x - cx;
                    double dy = y - cy;
                    double dist = Math.Sqrt(dx * dx + dy * dy);

                    int idx = y * stride + x * 4;

                    //在环内填充色相
                    if(dist >= innerR && dist < outerR)
                    {
                        double angle = Math.Atan2(dy, dx) * 180 / Math.PI;
                        if (angle < 0) angle += 360;
                        double hue = angle;
                        ColorConverter.HsvToRgb(hue, 1.0, 1.0, out byte r, out byte g, out byte b);

                        pixels[idx + 0] = b;   // BGRA
                        pixels[idx + 1] = g;
                        pixels[idx + 2] = r;
                        pixels[idx + 3] = 255;
                    }
                    else
                    {
                        // 环外透明
                        pixels[idx + 0] = 0;
                        pixels[idx + 1] = 0;
                        pixels[idx + 2] = 0;
                        pixels[idx + 3] = 0;
                    }
                }
            }
            var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bmp.Freeze();
            return bmp;
        }

        //创建饱和度/明度块
        public static BitmapSource CreateSatValueSquare(int size, double hue)
        {
            int stride = size * 4;
            byte[] pixels = new byte[stride * size];

            for (int y = 0; y < size; y++)
            {
                double v = 1.0 - (double)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    double s = (double)x / (size - 1);

                    HsvToRgb(hue, s, v, out byte r, out byte g, out byte b);

                    int idx = y * stride + x * 4;
                    pixels[idx + 0] = b;
                    pixels[idx + 1] = g;
                    pixels[idx + 2] = r;
                    pixels[idx + 3] = 255;
                }
            }

            var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bmp.Freeze();
            return bmp;
        }

        

    }
}
