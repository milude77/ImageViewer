using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ImageViewer.ViewModels;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace ImageViewer
{
    /// <summary>
    /// ColorPickerControl.xaml 的交互逻辑
    /// </summary>
    public partial class ColorPickerControl : UserControl
    {
        private readonly ColorPickerViewModel _viewModel;
        public ColorPickerControl()
        {
            InitializeComponent();
            _viewModel = new ColorPickerViewModel();
            DataContext = _viewModel;
        }

        private bool _hueDragging;

        private void HueRing_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _hueDragging = true;
            (sender as UIElement)?.CaptureMouse();
            UpdateHueFromRing(e.GetPosition(sender as IInputElement));
        }

        private void HueRing_MouseMove(object sender, MouseEventArgs e)
        {
            if (_hueDragging)
                UpdateHueFromRing(e.GetPosition(sender as IInputElement));
        }

        private void HueRing_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _hueDragging = false;
            (sender as UIElement)?.ReleaseMouseCapture();
        }

        private void HueRing_MouseLeave(object sender, MouseEventArgs e)
        {

        }

        private void UpdateHueFromRing(Point pos)
        {
            if (_viewModel is null) return;
            double size = HueRing.ActualWidth;   // 正方形，宽高相等
            double cx = size / 2.0;
            double cy = size / 2.0;

            double squareHalf = SatValueSquare.ActualWidth / 2.0;

            if (Math.Abs(pos.X - cx) <= squareHalf && Math.Abs(pos.Y - cy) <= squareHalf)
            {
                double s = (pos.X - (cx - squareHalf)) / SatValueSquare.ActualWidth;
                double v = 1.0 - (pos.Y - (cy - squareHalf)) / SatValueSquare.ActualWidth;
                _viewModel.Saturation = Math.Clamp(s, 0, 1);
                _viewModel.Value = Math.Clamp(v, 0, 1);
                return;
            }

            double angle = Math.Atan2(pos.Y - cy, pos.X - cx) * 180 / Math.PI;
            if (angle < 0) angle += 360;

            _viewModel.Hue = angle;   // 直接设置 Hue
        }

        ////更新色相/饱和度指示器坐标
        //private void UpdateIndicators()
        //{
        //    double size = HueRing.ActualWidth;
        //    double cx = size / 2.0;
        //    double cy = size / 2.0;

        //    double outerR = size / 2.0;
        //    double innerR = size / 2.0;
        //    double midR = (outerR + innerR) / 2.0;


        //    double hueRad = _viewModel.Hue * Math.PI / 180;

        //    Canvas.SetLeft(HueIndicator, cx + midR * Math.Cos(hueRad) - HueIndicator.Width / 2);
        //    Canvas.SetTop(HueIndicator, cy + midR * Math.Cos(hueRad) - HueIndicator.Height / 2);

        //    double sq = SatValueSquare.ActualWidth;
        //    double left = cx - sq / 2.0;
        //    double top = cy - sq / 2.0;
        //    double svX = left + _viewModel.Saturation * sq;
        //    double svY = top + (1.0 - _viewModel.Value) * sq;

        //    Canvas.SetLeft(SatValueIndicator, svX - SatValueIndicator.Width / 2);
        //    Canvas.SetLeft(SatValueIndicator, svY - SatValueIndicator.Height / 2);
        //}
    }
}
