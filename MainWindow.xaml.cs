using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Ink;
using System.Windows.Navigation;
using System.Windows.Shapes;
using CommunityToolkit.Mvvm;
using ImageViewer.Services;
using ImageViewer.ViewModels;

namespace ImageViewer
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public enum DrawMode { Brush, Erase, SquareOutline, CircleOutline, Arrow, Mosaic, Eyedropper };
    public partial class MainWindow : Window
    {

        private readonly MainViewModel _viewModel;
        public MainWindow()
        {
            InitializeComponent();
            _viewModel = new MainViewModel(new FilePicker());
            DataContext = _viewModel;
            _viewModel.ExitRequested += Close;
            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.BrushColor))
                {
                    SetBrush(_viewModel.BrushColor, _viewModel.BrushSize);
                }
            };
            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.BrushSize))
                {
                    SetBrush(_viewModel.BrushColor, _viewModel.BrushSize);
                }
            };
        }

        //鼠标滚轮缩放图片
        public void ImageBorder_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            double k = Math.Pow(1.1, e.Delta / 120.0);
            Point m = e.GetPosition(ImageBorder);
            Vector offset = VisualTreeHelper.GetOffset(ImageView);
            Point center = new Point(m.X - offset.X, m.Y - offset.Y);

            _viewModel.ZoomAt(center, k);

            e.Handled = true;
        }

        // 顺时针旋转， 逆时针旋转， 水平翻转， 垂直翻转， 重置

        /*获取Image标签中心点坐标*/
        private Point GetImageCenter()
        {
            if (_viewModel.SelectedImage is null) return default;
            Point point = new(ImageView.ActualWidth / 2, ImageView.ActualHeight / 2);
            return _viewModel.SelectedImage.Matrix.Transform(point);
        }
        private void RotateLeftButton_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.RotateAt(GetImageCenter(), 90);
        }

        private void RotateRightButton_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.RotateAt(GetImageCenter(), -90);
        }

        private void FlipHorizontalButton_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.FlipHorizontal(GetImageCenter());
        }

        private void FlipVerticalButton_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.FlipVertical(GetImageCenter());
        }

        private async void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            await _viewModel.ResetMatrix();
        }

        //鼠标拖动平移图片
        private bool _isDragging = false;
        private Point _lastMousePosition;


        public void ImageBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (_viewModel.IsEditing) return;
            _lastMousePosition = e.GetPosition(ImageBorder);
            ImageView.CaptureMouse();
            _isDragging = true;
            e.Handled = true;
        }

        public void ImageBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (ImageView.IsMouseCaptured)
            {
                ImageView.ReleaseMouseCapture();
            }
            _isDragging = false;
        }

        //鼠标移入ImageView区域
        private void ImageBorder_MouseMove(object sender, MouseEventArgs e)
        {
            if (_viewModel.SelectedImage is null) return;

            if (_isDragging)
            {
                Point currentMousePosition = e.GetPosition(ImageBorder);
                Vector delta = currentMousePosition - _lastMousePosition;
                _viewModel.Translate(delta.X, delta.Y);
                _lastMousePosition = currentMousePosition;
            }
            else
            {
                Point local = e.GetPosition(ImageView);
                if (_viewModel.SelectedImage.OriginalSource is null || _viewModel.SelectedImage.OriginalSource is not BitmapSource bitmap) return;

                int px = (int)(local.X / ImageView.RenderSize.Width * bitmap.PixelWidth);
                int py = (int)(local.Y / ImageView.RenderSize.Height * bitmap.PixelHeight);

                _viewModel.PickColorAt(px, py);
            }
        }

        //鼠标移出ImageView区域时隐藏像素RGB信息
        private void Clear_RGBInfo(object sender, MouseEventArgs e)
        {
            _viewModel.ClearRGBInfo();
        }

        private void ListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        //双击缩略图进入编辑模式
        private const double ThumbWidth = 160;
        private const double EditToolDrawWidth = 160;
        private void ThumbList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var item = ItemsControl.ContainerFromElement(ThumbList, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (item is null) return;
            item.IsSelected = true;
            EnterEditMode();
        }

        private void EnterEditMode()
        {
            AnimateColumn(ThumbColumn, ThumbWidth, 0);
            AnimateColumn(EditColumn, 0, EditToolDrawWidth);
        }

        private void ExitEditMode(object sender, RoutedEventArgs e)
        {
            DrawCanvas.EditingMode = InkCanvasEditingMode.None;
            AnimateColumn(ThumbColumn, 0, ThumbWidth);
            AnimateColumn(EditColumn, EditToolDrawWidth, 0);
            _viewModel.ExitEdit();
        }

        private void AnimateColumn(ColumnDefinition column, double from, double to)
        {
            var anim = new GridLengthAnimation
            {
                From = new GridLength(from),
                To = new GridLength(to),
                Duration = TimeSpan.FromMilliseconds(250)
            };


            anim.Completed += (_, _) => column.Width = new GridLength(to);
            column.BeginAnimation(ColumnDefinition.WidthProperty, anim);
        }

        private void Mode_ButtonClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: DrawMode mode })
            {
                SwichEditMode(mode);
            }
        }

        //编辑工具模式选择
        private void SwichEditMode(DrawMode mode)
        {
            switch (mode)
            {
                //进入画笔模式
                case DrawMode.Brush:
                    _viewModel.IsEditing = true;
                    DrawCanvas.Visibility = Visibility.Visible;
                    DrawCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    var color = _viewModel.BrushColor;
                    SetBrush(color, 3);
                    break;
                //橡皮擦
                case DrawMode.Erase:
                    DrawCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    break;
                //矩形工具
                case DrawMode.SquareOutline:
                    _viewModel.IsEditing = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //圆形工具
                case DrawMode.CircleOutline:
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //箭头工具
                case DrawMode.Arrow:
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //马赛克
                case DrawMode.Mosaic:
                    break;
                //吸管
                case DrawMode.Eyedropper:
                    break;

            }
        }

        private Color _brushColor;
        private double _thickness;

        //设置画笔取色/粗细
        private void SetBrush(Color color, double thickness)
        {
            _brushColor = color;
            _thickness = thickness;

            DrawCanvas.DefaultDrawingAttributes = new DrawingAttributes
            {
                Color = color,
                Width = thickness,
                Height = thickness,
                IsHighlighter = false
            };
        }


        //形状画布鼠标捕获
        private Point _shape_start_point;
        private Rectangle? _rectangle;
        private bool _isDrawing;
        private void ShapeCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _isDrawing = true;
            
            _shape_start_point = e.GetPosition(ShapeCanvas);
            ShapeCanvas.CaptureMouse();
            _rectangle = new Rectangle
            {
                Stroke = new SolidColorBrush(_brushColor),
                StrokeThickness = _thickness,
                Fill = Brushes.Transparent

            };

            Canvas.SetLeft(_rectangle, _shape_start_point.X);
            Canvas.SetTop(_rectangle, _shape_start_point.Y);
            ShapeCanvas.Children.Add(_rectangle);
            e.Handled = true;
        }

        private void ShapeCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_rectangle is null || !_isDrawing) return;
            Point currentPoint = e.GetPosition(ShapeCanvas);
            double x = Math.Min(currentPoint.X, _shape_start_point.X);
            double y = Math.Min(currentPoint.Y, _shape_start_point.Y);
            Canvas.SetLeft(_rectangle, x);
            Canvas.SetTop(_rectangle, y);
            _rectangle.Width = Math.Abs(currentPoint.X - _shape_start_point.X);
            _rectangle.Height = Math.Abs(currentPoint.Y - _shape_start_point.Y);
            e.Handled = true;
        }

        private void ShapeCanvas_MouseLeftButtonUp(object sender, MouseEventArgs e)
        {
            ShapeCanvas.ReleaseMouseCapture();
            _isDrawing = false;
            _rectangle = null;
            e.Handled = true;
        }
    }
}