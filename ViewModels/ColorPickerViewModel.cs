using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using ColorConverter =  ImageViewer.Services.ColorConverter;
using Point = System.Windows.Point;

namespace ImageViewer.ViewModels
{
    public partial class ColorPickerViewModel:ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedColor))]
        [NotifyPropertyChangedFor(nameof(Hex))]
        private double hue;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedColor))]
        [NotifyPropertyChangedFor(nameof(Hex))]
        private double saturation;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SelectedColor))]
        [NotifyPropertyChangedFor(nameof(Hex))]
        private double value;

        [ObservableProperty]
        private byte red;

        [ObservableProperty]
        private byte green;

        [ObservableProperty]
        private byte blue;

        private bool _syncing;

        //初始颜色：红色
        public ColorPickerViewModel()
        {
            hue = 0;
            saturation = 1;
            value = 1;
            SyncToRgb();
        }

        partial void OnHueChanged(double value)
        {
            SyncToRgb();
        }

        partial void OnSaturationChanged(double value)
        {
            SyncToRgb();
        }

        partial void OnValueChanged(double value)
        {
            SyncToRgb();
        }

        partial void OnRedChanged(byte value)
        {
            SyncToHsv();
        }

        partial void OnGreenChanged(byte value)
        {
            SyncToHsv();
        }

        partial void OnBlueChanged(byte value)
        {
            SyncToHsv();
        }

        public Color SelectedColor => ColorConverter.HsvToColor(Hue, Saturation, Value);

        public string Hex => $"#{Red:X2}{Green:X2}{Blue:X2}";

        public string RgbText => $"R:{Red} G:{Green} B:{Blue}";

        public BitmapSource HueRingBitmap => ColorConverter.CreateHueRing(150);



        private void SyncToRgb()
        {
            if (_syncing) return;
            _syncing = true;
            ColorConverter.HsvToRgb(Hue, Saturation, Value, out byte r, out byte g, out byte b);

            Red = r;
            Green = g;
            Blue = b;

            _syncing = false;
        }

        private void SyncToHsv()
        {
            if (_syncing) return;
            _syncing = true;
            ColorConverter.RgbToHsv(Red, Green, Blue, out double h, out double s, out double v);

            Hue = h;
            Saturation = s;
            Value = v;

            _syncing = false;
        }

        public void setHueFromPosition(double ratio)
        {
            ratio = Math.Clamp(ratio, 0, 1);
            Hue = ratio * 360;
        }

        public void SetHueFromPoint(Point mousePos, double size)
        {
            double cx = size / 2.0;
            double cy = size / 2.0;

            double dx = mousePos.X - cx;
            double dy = mousePos.Y - cy;

            double angle = Math.Atan2(dy, dx) * 180 / Math.PI;
            if (angle < 0) angle += 360;

            Hue = angle;
        }
    }
}
