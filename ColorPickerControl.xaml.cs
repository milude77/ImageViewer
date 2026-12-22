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

        private void UpdateHueFromRing(Point pos)
        {
            if (_viewModel is null) return;
            double size = HueRing.ActualWidth;   // 正方形，宽高相等
            double cx = size / 2.0;
            double cy = size / 2.0;

            double angle = Math.Atan2(pos.Y - cy, pos.X - cx) * 180 / Math.PI;
            if (angle < 0) angle += 360;

            _viewModel.Hue = angle;   // 直接设置 Hue
        }
    }
}
