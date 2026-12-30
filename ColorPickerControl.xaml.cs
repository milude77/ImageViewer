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

        //控件对外暴露属性
        public static readonly DependencyProperty SelectedColorProperty =
            DependencyProperty.Register(
                nameof(SelectedColor),
                typeof(Color),
                typeof(ColorPickerControl),
                new FrameworkPropertyMetadata(
                    Colors.Red,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnSelectedColorChanged
                 ) );

        public static readonly DependencyProperty BrushSizeProperty =
            DependencyProperty.Register(
                nameof(BrushSize),
                typeof(double),
                typeof(ColorPickerControl),
                new FrameworkPropertyMetadata(
                    1.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public Color SelectedColor
        {
            get => (Color)GetValue(SelectedColorProperty);
            set => SetValue(SelectedColorProperty, value);
        }
        //监听吸管取色传来的颜色变化回调
        private bool _syncing;   // 防重入

        private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (ColorPickerControl)d;
            if (control._syncing) return;   // 防死循环（内部触发时跳过）

            control._syncing = true;
            try
            {
                control.SyncIndicatorsToColor((Color)e.NewValue);
            }
            finally
            {
                control._syncing = false;
            }
        }

        private void SyncIndicatorsToColor(Color color)
        {
            _viewModel.Red = color.R;
            _viewModel.Green = color.G;
            _viewModel.Blue = color.B;
            _viewModel.SyncToHsv();
        }



        public double BrushSize
        {
            get => (double)GetValue(BrushSizeProperty);
            set => SetValue(BrushSizeProperty, value);
        }


        private readonly ColorPickerViewModel _viewModel;
        public ColorPickerControl()
        {
            InitializeComponent();
            _viewModel = new ColorPickerViewModel();
            DataContext = _viewModel;
            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ColorPickerViewModel.SelectedColor)) SelectedColor = _viewModel.SelectedColor;
            };
        }

        private enum PickRegion { None, Hue, SatValue }
        private PickRegion _activeRegion = PickRegion.None;

        private void PickerArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var pos = e.GetPosition(PickerArea);

            _activeRegion = RegionAt(pos);

            if(_activeRegion == PickRegion.None)
            {
                PickerArea.ReleaseMouseCapture();
                return;
            }

            PickerArea.CaptureMouse();
            ApplyUpdate(pos);
            e.Handled = true;
        }

        private void PickerArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (_activeRegion == PickRegion.None) return;
            if (!PickerArea.IsMouseCaptured) return;
            ApplyUpdate(e.GetPosition(PickerArea));
            e.Handled = true;
        }

        private void PickerArea_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _activeRegion = PickRegion.None;
            PickerArea.ReleaseMouseCapture();
            e.Handled = true;
        }

        private PickRegion RegionAt(Point pos)
        {
            double size = HueRing.ActualWidth;
            double cx = size / 2.0;
            double cy = size / 2.0;

            double sq = SatValueSquare.ActualWidth;
            double half = sq / 2.0;
            if (Math.Abs(pos.X - cx) < half && Math.Abs(pos.Y - cy) <= half) return PickRegion.SatValue;

            double outerR = size / 2.0;
            double innerR = outerR * 0.7;
            double dist = Math.Sqrt((pos.X - cx) * (pos.X - cx) + (pos.Y - cy) * (pos.Y - cy));
            if (dist >= innerR && dist <= outerR) return PickRegion.Hue;

            return PickRegion.None;
        }

        private void ApplyUpdate(Point pos)
        {
            if(_activeRegion == PickRegion.Hue)
            {
                UpdateHueFromRing(pos);
            }
            else if(_activeRegion == PickRegion.SatValue)
            {
                UpdateSatValue(pos);
            }
        }

        //更新色相环指示器位置
        private void UpdateHueFromRing(Point pos)
        {
            if (_viewModel is null) return;
            double size = HueRing.ActualWidth;   // 正方形，宽高相等
            double cx = size / 2.0;
            double cy = size / 2.0;
            double angle = Math.Atan2(pos.Y - cy, pos.X - cx) * 180 / Math.PI;
            if (angle < 0) angle += 360;

            _viewModel.Hue = angle;
        }

        //更新饱和度块指示器位置
        private void UpdateSatValue(Point pos)
        {
            if (_viewModel is null) return;
            double size = HueRing.ActualWidth;   // 正方形，宽高相等
            double cx = size / 2.0;
            double cy = size / 2.0;
            double squareHalf = SatValueSquare.ActualWidth / 2.0;
            double s = (pos.X - (cx - squareHalf)) / SatValueSquare.ActualWidth;
            double v = 1.0 - (pos.Y - (cy - squareHalf)) / SatValueSquare.ActualWidth;
            _viewModel.Saturation = Math.Clamp(s, 0, 1);
            _viewModel.Value = Math.Clamp(v, 0, 1);
        }
    }
}
