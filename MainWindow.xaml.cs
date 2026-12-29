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
using System.Windows.Controls.Primitives;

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

            SizeChanged += (_, e) =>
            {
                _viewModel.BorderSizeChange(e.NewSize.Width - ImageTool.ActualWidth - ColorPaletee.ActualWidth - 50, e.NewSize.Height - InfoLab.ActualHeight - MartixOptions.ActualHeight - 50);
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
            _viewModel.IsEditing = false;
            DrawCanvas.IsHitTestVisible = false;
            ShapeCanvas.IsHitTestVisible = false;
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

        private ToggleButton? _currentToolButton;
        private void Mode_ButtonClick(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton { Tag: DrawMode mode } toggleBtn )
            {
                if (_currentToolButton is not null && _currentToolButton != toggleBtn) _currentToolButton.IsChecked = false;
                _currentToolButton = toggleBtn;
                toggleBtn.IsChecked = true;
                SwichEditMode(mode);
            }
        }

        //编辑工具模式选择
        private DrawMode _currentShape;
        private void SwichEditMode(DrawMode mode)
        {
            var color = _viewModel.BrushColor;
            SetBrush(color, 3);
            _viewModel.IsEditing = true;
            switch (mode)
            {
                //进入画笔模式
                case DrawMode.Brush:
                    DrawCanvas.IsHitTestVisible = true;
                    ShapeCanvas.IsHitTestVisible = false;
                    DrawCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                //橡皮擦
                case DrawMode.Erase:
                    DrawCanvas.IsHitTestVisible = true;
                    ShapeCanvas.IsHitTestVisible = false;
                    DrawCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    break;
                //矩形工具
                case DrawMode.SquareOutline:
                    _currentShape = DrawMode.SquareOutline;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //圆形工具
                case DrawMode.CircleOutline:
                    _currentShape = DrawMode.CircleOutline;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //箭头工具
                case DrawMode.Arrow:
                    _currentShape = DrawMode.Arrow;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    _currentShape = DrawMode.Arrow;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //马赛克
                case DrawMode.Mosaic:
                    _currentShape = DrawMode.Mosaic;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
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
        private Shape? _rectangle;
        private bool _isDrawing;

        // 涂抹马赛克：记录本次涂抹产生的所有格子，用于整体撤销
        private List<Shape>? _mosaicCells;
        private Point _lastMosaicPoint;

        private void DrawingShape<T>() where T : Shape, new()
        {
             var shape = new T
            {
                Stroke = new SolidColorBrush(_brushColor),
                StrokeThickness = _thickness,
                Fill = Brushes.Transparent

            };
            _rectangle = shape;

        }
        private void ShapeCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _isDrawing = true;
            
            _shape_start_point = e.GetPosition(ShapeCanvas);
            ShapeCanvas.CaptureMouse();

            // 涂抹马赛克：开始一次涂抹
            if (_currentShape == DrawMode.Mosaic)
            {
                _mosaicCells = new List<Shape>();
                _lastMosaicPoint = _shape_start_point;
                PaintMosaicCell(_shape_start_point);
                e.Handled = true;
                return;
            }

            switch (_currentShape) 
            {
                case DrawMode.SquareOutline:
                    DrawingShape<Rectangle>();
                    break;
                case DrawMode.CircleOutline:
                    DrawingShape<Ellipse>();
                    break;
                case DrawMode.Arrow:
                    _rectangle = _viewModel.BuildArrow(_shape_start_point, _shape_start_point,
                            new SolidColorBrush(_brushColor), _thickness);
                    ShapeCanvas.Children.Add(_rectangle);
                    break;
            }
            if(_currentShape == DrawMode.SquareOutline || _currentShape == DrawMode.CircleOutline ){
                Canvas.SetLeft(_rectangle, _shape_start_point.X);
                Canvas.SetTop(_rectangle, _shape_start_point.Y);
                ShapeCanvas.Children.Add(_rectangle);
            }
            e.Handled = true;
        }

        private void ShapeCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            Point cur = e.GetPosition(ShapeCanvas);
            if (!_isDrawing) return;

            // 涂抹马赛克：沿路径补格子
            if (_currentShape == DrawMode.Mosaic)
            {
                PaintMosaicLine(_lastMosaicPoint, cur);
                _lastMosaicPoint = cur;
                e.Handled = true;
                return;
            }

            if (_rectangle is null) return;
            if (_currentShape == DrawMode.SquareOutline || _currentShape == DrawMode.CircleOutline)
            {
                Point currentPoint = cur;
                double x = Math.Min(currentPoint.X, _shape_start_point.X);
                double y = Math.Min(currentPoint.Y, _shape_start_point.Y);
                Canvas.SetLeft(_rectangle, x);
                Canvas.SetTop(_rectangle, y);
                _rectangle.Width = Math.Abs(currentPoint.X - _shape_start_point.X);
                _rectangle.Height = Math.Abs(currentPoint.Y - _shape_start_point.Y);
            }
            else if(_currentShape == DrawMode.Arrow)
            {
                var arrow = _viewModel.BuildArrow(_shape_start_point, cur, new SolidColorBrush(_brushColor), _thickness);
                ((Path)_rectangle).Data = arrow.Data;
                ((Path)_rectangle).Stroke = arrow.Stroke;
                ((Path)_rectangle).StrokeThickness = arrow.StrokeThickness;
                ((Path)_rectangle).Fill = arrow.Fill;
            }
            e.Handled = true;
        }

        private void ShapeCanvas_MouseLeftButtonUp(object sender, MouseEventArgs e)
        {
            if (!_isDrawing) return;
            ShapeCanvas.ReleaseMouseCapture();

            if(_currentShape == DrawMode.Mosaic)
            {
                // 把本次涂抹的所有格子作为一个整体撤销单元
                var cells = _mosaicCells;
                if (cells is { Count: > 0 })
                {
                    _undoOptions.Push(() => { foreach (var r in cells) ShapeCanvas.Children.Remove(r); });
                    _options.Push(cells);
                    _redoOptions.Clear();
                    CommandManager.InvalidateRequerySuggested();
                }
                _mosaicCells = null;
                _isDrawing = false;
                e.Handled = true;
                return;
            }

            var shape = _rectangle;
            if (shape is not null)
            {
                _undoOptions.Push(() => { 
                    ShapeCanvas.Children.Remove(shape);

                });

                _options.Push(new List<Shape> { shape });

                _redoOptions.Clear();
                CommandManager.InvalidateRequerySuggested();
            }

            _isDrawing = false;
            _rectangle = null;
            e.Handled = true;
        }

        private readonly Stack<Action> _undoOptions = new();
        private readonly Stack<List<Shape>> _options = new();
        private readonly Stack<Action> _redoOptions = new();


        //撤销
        private void Undo_Option(object sender, ExecutedRoutedEventArgs  e)
        {
            if (_undoOptions.Count > 0 && _options.Count > 0)
            {
                var shapes = _options.Pop();
                _undoOptions.Pop().Invoke();

                _redoOptions.Push(() =>
                {
                    _options.Push(shapes);
                    foreach (var s in shapes) ShapeCanvas.Children.Add(s);
                });
            }
        }

        private void Undo_CanOption(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = _undoOptions.Count > 0 && _options.Count > 0;
        }

        //重做
        private void Redo_Option(object sender, ExecutedRoutedEventArgs e)
        {
            if (_redoOptions.Count > 0)
            {
                _redoOptions.Pop().Invoke();
                var shapes = _options.Peek();
                _undoOptions.Push(() => { foreach (var s in shapes) ShapeCanvas.Children.Remove(s); });
            }
        }

        private void Redo_CanOption(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = _redoOptions.Count > 0;
        }

        private const int MosaicCellSize = 12;

        //涂抹马赛克：在 p 位置铺一个格子（颜色取该点像素色）
        private void PaintMosaicCell(Point p)
        {
            var image = _viewModel.SelectedImage;
            if (image?.SamplingBitmap is not BitmapSource bmp) return;

            // 对齐到格子网格，保证涂抹时格子整齐
            int cell = MosaicCellSize;
            int gx = (int)(p.X / cell) * cell;
            int gy = (int)(p.Y / cell) * cell;
            if (gx < 0 || gy < 0 || gx >= bmp.PixelWidth || gy >= bmp.PixelHeight) return;

            Color c = Colors.Black;
            if (_viewModel.TryGetPixelInfo(gx, gy, out Color picked)) c = picked;

            var rect = new Rectangle
            {
                Fill = new SolidColorBrush(c),
                Width = Math.Min(cell, bmp.PixelWidth - gx),
                Height = Math.Min(cell, bmp.PixelHeight - gy)
            };
            Canvas.SetLeft(rect, gx);
            Canvas.SetTop(rect, gy);
            ShapeCanvas.Children.Add(rect);
            _mosaicCells?.Add(rect);
        }

        //从上一笔位置到当前位置插值补格子，保证涂抹路径连续
        private void PaintMosaicLine(Point from, Point to)
        {
            double dist = (to - from).Length;
            if (dist <= 0) { PaintMosaicCell(to); return; }

            int cell = MosaicCellSize;
            int steps = (int)(dist / (cell * 0.5)) + 1; // 每半格采样一次，避免漏格
            for (int i = 0; i <= steps; i++)
            {
                double t = (double)i / steps;
                Point p = new(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
                PaintMosaicCell(p);
            }
        }

        //捕获ImageBorderSize变化
        private void ImageBorder_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double borderNewWidth = e.NewSize.Width;
            double borderNewHeight = e.NewSize.Height;

            _viewModel.BorderSizeChange(borderNewWidth, borderNewHeight);
        }
    }
}