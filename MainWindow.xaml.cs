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
    public enum DrawMode { Brush, Erase, SquareOutline, CircleOutline, Arrow, Mosaic, Eyedropper, HandTool };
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

            SizeChanged += (_, _) => UpdateBorderSize();


            _viewModel.CompositeProvider = RenderComposite;

            // 画笔/橡皮擦的笔迹进入撤销栈
            DrawCanvas.StrokeCollected += DrawCanvas_StrokeCollected;
            DrawCanvas.StrokeErasing += DrawCanvas_StrokeErasing;

            // 切图时切换画布内容
            _viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.SelectedImage))
                {
                    RestoreEditState();
                }
            };

        }

        // 启动时传入命令行参数里的文件路径
        public void OpenFiles(string[] filePaths)
        {
            _ = _viewModel.OpenFilesAsync(filePaths);
        }

        // 拖拽判定：只有拖入的是受支持的图片文件才显示可放置
        private static bool HasSupportedDrop(IDataObject data)
        {
            return data.GetDataPresent(DataFormats.FileDrop)
                && data.GetData(DataFormats.FileDrop) is string[] files
                && files.Any(MainViewModel.IsSupportedImage);
        }

        private void Window_PreviewDragOver(object sender, DragEventArgs e)
        {
            e.Effects = HasSupportedDrop(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void Window_PreviewDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
            if (!files.Any(MainViewModel.IsSupportedImage)) return;
            e.Handled = true;
            _ = _viewModel.OpenFilesAsync(files);
        }

        private void UpdateBorderSize()
        {
            double width = Width - ImageTool.ActualWidth - 50 - ColorPaletee.ActualWidth;
            double height = Height - InfoLab.ActualHeight - MartixOptions.ActualHeight - 50;
            _viewModel.BorderSizeChange(width, height);
        }

        // 切图时重建 ShapeCanvas 形状
        private void RestoreEditState()
        {
            var item = _viewModel.SelectedImage;

            // 笔迹：整体切换引用
            DrawCanvas.Strokes = item?.Strokes ?? new StrokeCollection();

            // 形状：清空并重建
            ShapeCanvas.Children.Clear();
            if (item?.Shapes is not null)
            {
                foreach (var shape in item.Shapes)
                {
                    ShapeCanvas.Children.Add(shape);
                }
            }
        }

        // 笔迹压入撤销栈
        private void DrawCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            var stroke = e.Stroke;
            var item = _viewModel.SelectedImage;
            UndoStack.Push((
                undo: () => item?.Strokes.Remove(stroke),
                redo: () => item?.Strokes.Add(stroke)));
            RedoStack.Clear();
            CommandManager.InvalidateRequerySuggested();
        }

        // 擦掉的笔迹压入统一撤销栈
        private void DrawCanvas_StrokeErasing(object sender, InkCanvasStrokeErasingEventArgs e)
        {
            var erased = e.Stroke;
            if (erased is null) return;

            var item = _viewModel.SelectedImage;
            UndoStack.Push((
                undo: () => item?.Strokes.Add(erased),
                redo: () => item?.Strokes.Remove(erased)));
            RedoStack.Clear();
            CommandManager.InvalidateRequerySuggested();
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
        // 调色盘抽屉展开宽度
        private const double PaletteWidth = 232;
        private bool _isPaletteOpen = false;

        // 开/关调色盘（改变窗口宽度，让调色盘从窗口外滑入/滑出）
        private void TogglePaletteButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isPaletteOpen)
            {
                // 收起：动画列宽/窗口，结束后 Collapsed 并重算图片区尺寸
                AnimateColumn(PaletteColumn, PaletteWidth, 0);
                AnimateWindowWidth(Width, Math.Max(Width - PaletteWidth, MinWidth), () =>
                {
                    ColorPaletee.Visibility = Visibility.Collapsed;
                    UpdateBorderSize();
                });
            }
            else
            {
                // 展开：先 Visible，动画窗口/列宽，结束后重算图片区尺寸
                ColorPaletee.Visibility = Visibility.Visible;
                AnimateWindowWidth(Width, Width + PaletteWidth, () =>
                {
                    UpdateBorderSize();
                });
                AnimateColumn(PaletteColumn, 0, PaletteWidth);
            }
            _isPaletteOpen = !_isPaletteOpen;
        }

        // 动画改变窗口宽度（可带完成后回调）
        private void AnimateWindowWidth(double from, double to, Action? completed = null)
        {
            var anim = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(250))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            anim.Completed += (_, _) =>
            {
                Width = to;
                completed?.Invoke();
            };
            BeginAnimation(Window.WidthProperty, anim);
        }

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

        private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        // 注册文件关联：让 .jpg/.jpeg/.png/.bmp 能在「打开方式」列表里选到本程序
        private void RegisterAssociation_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string exePath = Environment.ProcessPath ?? string.Empty;
                if (string.IsNullOrEmpty(exePath)) return;

                string[] extensions = { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".webp" };
                string progId = "ImageViewer.Image";

                using var root = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes");
                // 注册 ProgID
                using (var progKey = root.CreateSubKey(progId))
                {
                    progKey.SetValue(null, "ImageViewer 图片");
                    using var cmdKey = progKey.CreateSubKey(@"shell\open\command");
                    cmdKey.SetValue(null, $"\"{exePath}\" \"%1\"");
                }

                // 每个扩展名指向该 ProgID
                foreach (var ext in extensions)
                {
                    using var extKey = root.CreateSubKey(ext);
                    extKey.SetValue(null, progId);
                }

                // 通知系统图标/关联已变更
                NativeMethods.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

                MessageBox.Show(
                    "文件关联注册成功！\n\n现在可以在图片文件上右键 →「打开方式」→「选择其他应用」里找到 ImageViewer，\n勾选「始终使用此应用打开 .xxx 文件」即可设为默认。",
                    "ImageViewer",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("注册文件关联失败：" + ex.Message, "ImageViewer", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            ImageView.Cursor = Cursors.Arrow;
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
                    _currentShape = DrawMode.Eyedropper;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    break;
                //手型工具
                case DrawMode.HandTool:
                    _currentShape = DrawMode.HandTool;
                    DrawCanvas.IsHitTestVisible = false;
                    ShapeCanvas.IsHitTestVisible = true;
                    ShapeCanvas.Visibility = Visibility.Visible;
                    ImageView.Cursor = Cursors.Hand;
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
        private Point _lastMosaicPoint;

        private bool _handToolMove;

        // 马赛克拖框打码的预览矩形
        private Rectangle? _mosaicPreview;

        // SelectedImage 独立的撤销/重做栈
        private Stack<(Action undo, Action redo)> UndoStack => _viewModel.SelectedImage?.UndoStack ?? _emptyUndo;
        private Stack<(Action undo, Action redo)> RedoStack => _viewModel.SelectedImage?.RedoStack ?? _emptyRedo;
        private readonly Stack<(Action undo, Action redo)> _emptyUndo = new();
        private readonly Stack<(Action undo, Action redo)> _emptyRedo = new();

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

            // 马赛克拖框打码：按下时创建预览矩形（和框选一致）
            if (_currentShape == DrawMode.Mosaic)
            {
                _mosaicPreview = new Rectangle
                {
                    Stroke = new SolidColorBrush(Colors.Black),
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    Fill = Brushes.Transparent
                };
                Canvas.SetLeft(_mosaicPreview, _shape_start_point.X);
                Canvas.SetTop(_mosaicPreview, _shape_start_point.Y);
                _mosaicPreview.Width = 0;
                _mosaicPreview.Height = 0;
                ShapeCanvas.Children.Add(_mosaicPreview);
                e.Handled = true;
                return;
            }

            //吸管取色
            if(_currentShape == DrawMode.Eyedropper)
            { 
               
                if (_viewModel.SelectedImage is null || _viewModel.SelectedImage.OriginalSource is null || _viewModel.SelectedImage.OriginalSource is not BitmapSource bitmap) return;

                var matrix = _viewModel.SelectedImage.Matrix;
                Point p = e.GetPosition(ImageView);
                int px = (int)p.X;
                int py = (int)p.Y;
                Color curPixel = Colors.Black;
                if (_viewModel.TryGetPixelInfo(px, py, out Color c)) curPixel = c;
                _viewModel.BrushColor = curPixel;

            }

            //手型工具
            if(_currentShape == DrawMode.HandTool)
            {
                _handToolMove = true;
                _shape_start_point = e.GetPosition(ImageBorder);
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

            // 马赛克拖框：更新预览矩形
            if (_currentShape == DrawMode.Mosaic)
            {
                if (_mosaicPreview is null) return;
                double x = Math.Min(cur.X, _shape_start_point.X);
                double y = Math.Min(cur.Y, _shape_start_point.Y);
                Canvas.SetLeft(_mosaicPreview, x);
                Canvas.SetTop(_mosaicPreview, y);
                _mosaicPreview.Width = Math.Abs(cur.X - _shape_start_point.X);
                _mosaicPreview.Height = Math.Abs(cur.Y - _shape_start_point.Y);
                e.Handled = true;
                return;
            }
            //手型工具拖拽图片
            if(_currentShape == DrawMode.HandTool && _handToolMove)
            {
                Point currentMousePosition = e.GetPosition(ImageBorder);
                Vector delta = currentMousePosition - _shape_start_point;
                _viewModel.Translate(delta.X, delta.Y);
                _shape_start_point = currentMousePosition;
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
                var preview = _mosaicPreview;
                if (preview is not null && preview.Width > 0 && preview.Height > 0)
                {
                    double left = Canvas.GetLeft(preview);
                    double top = Canvas.GetTop(preview);
                    ApplyMosaicRegion(new Rect(left, top, preview.Width, preview.Height));
                    ShapeCanvas.Children.Remove(preview);
                }
                _mosaicPreview = null;
                _lastMosaicPoint = default;
                _isDrawing = false;
                e.Handled = true;
                return;
            }

            if (_currentShape == DrawMode.HandTool)
            {
                _handToolMove = false;
            }

            var shape = _rectangle;
            if (shape is not null)
            {
                // 供切图时重建形状画布
                var item = _viewModel.SelectedImage;
                item?.Shapes.Add(shape);

                UndoStack.Push((
                    undo: () => { ShapeCanvas.Children.Remove(shape); item?.Shapes.Remove(shape); },
                    redo: () => { ShapeCanvas.Children.Add(shape); item?.Shapes.Add(shape); }));
                RedoStack.Clear();

                _isDrawing = false;
                _rectangle = null;
                e.Handled = true;
                return;
            }

            _isDrawing = false;
            _rectangle = null;
            e.Handled = true;
        }

        //撤销
        private void Undo_Option(object sender, ExecutedRoutedEventArgs  e)
        {
            if (UndoStack.Count == 0) return;

            var (undo, redo) = UndoStack.Pop();
            undo();
            RedoStack.Push((undo, redo));
            CommandManager.InvalidateRequerySuggested();
        }

        private void Undo_CanOption(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = UndoStack.Count > 0;
        }

        //重做
        private void Redo_Option(object sender, ExecutedRoutedEventArgs e)
        {
            if (RedoStack.Count == 0) return;

            var (undo, redo) = RedoStack.Pop();
            redo();
            UndoStack.Push((undo, redo));
            CommandManager.InvalidateRequerySuggested();
        }

        private void Redo_CanOption(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = RedoStack.Count > 0;
        }

        private const int MosaicCellSize = 12;

        private WriteableBitmap? EnsureMosaicBitmap()
        {
            var image = _viewModel.SelectedImage;
            if (image is null) return null;

            if (image.MosaicBitmap is null)
            {
                if (image.OriginalSource is not BitmapSource src) return null;
                // 可写位图，初始全透明
                var wb = new WriteableBitmap(src.PixelWidth, src.PixelHeight, 96, 96, PixelFormats.Bgra32, null);
                image.MosaicBitmap = wb;
            }
            return image.MosaicBitmap;
        }

        // 保存当前马赛克位图的像素快照
        private byte[]? CaptureMosaicSnapshot()
        {
            var wb = EnsureMosaicBitmap();
            if (wb is null) return null;

            int stride = wb.PixelWidth * 4;
            var snapshot = new byte[stride * wb.PixelHeight];
            wb.CopyPixels(snapshot, stride, 0);
            return snapshot;
        }

        // 把像素快照写回马赛克位图
        private void RestoreMosaicSnapshot(byte[] snapshot)
        {
            var wb = EnsureMosaicBitmap();
            if (wb is null) return;
            int stride = wb.PixelWidth * 4;
            wb.WritePixels(new Int32Rect(0, 0, wb.PixelWidth, wb.PixelHeight), snapshot, stride, 0);
        }

        // 涂抹马赛克
        private void PaintMosaicCell(Point p)
        {
            var wb = EnsureMosaicBitmap();
            if (wb is null) return;

            int cell = MosaicCellSize;
            int gx = (int)(p.X / cell) * cell;
            int gy = (int)(p.Y / cell) * cell;
            if (gx < 0 || gy < 0 || gx >= wb.PixelWidth || gy >= wb.PixelHeight) return;

            // 取该格的代表色
            Color c = Colors.Black;
            if (_viewModel.TryGetPixelInfo(gx, gy, out Color picked)) c = picked;

            int w = Math.Min(cell, wb.PixelWidth - gx);
            int h = Math.Min(cell, wb.PixelHeight - gy);

            // 将该格子区域填充为纯色（BGRA 顺序）
            int stride = wb.PixelWidth * 4;
            var row = new byte[w * 4];
            for (int i = 0; i < w; i++)
            {
                row[i * 4 + 0] = c.B;
                row[i * 4 + 1] = c.G;
                row[i * 4 + 2] = c.R;
                row[i * 4 + 3] = c.A;
            }

            for (int y = 0; y < h; y++)
            {
                var rect = new Int32Rect(gx, gy + y, w, 1);
                wb.WritePixels(rect, row, w * 4, 0);
            }
        }

        // 把rect覆盖的格子写进马赛克位图
        private void ApplyMosaicRegion(Rect region)
        {
            var wb = EnsureMosaicBitmap();
            if (wb is null) return;

            // 保存打码前的快照，构造撤销/重做动作
            var before = CaptureMosaicSnapshot();
            if (before is null) return;

            int cell = MosaicCellSize;
            int startGx = (int)(region.X / cell) * cell;
            int startGy = (int)(region.Y / cell) * cell;
            int endX = (int)((region.X + region.Width) / cell) * cell;
            int endY = (int)((region.Y + region.Height) / cell) * cell;

            // 遍历框覆盖的所有格子
            for (int gy = startGy; gy <= endY; gy += cell)
            {
                for (int gx = startGx; gx <= endX; gx += cell)
                {
                    PaintMosaicCell(new Point(gx, gy));
                }
            }

            // 打码后的快照
            var after = CaptureMosaicSnapshot();
            if (after is null) return;

            // 撤销和重做均为恢复快照
            UndoStack.Push((
                undo: () => RestoreMosaicSnapshot(before),
                redo: () => RestoreMosaicSnapshot(after)));
            RedoStack.Clear();
            CommandManager.InvalidateRequerySuggested();
        }

        //捕获ImageBorderSize变化
        private void ImageBorder_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double borderNewWidth = e.NewSize.Width;
            double borderNewHeight = e.NewSize.Height;

            _viewModel.BorderSizeChange(borderNewWidth, borderNewHeight);
        }

        //将编辑图层烘焙进原图
        private BitmapSource? RenderComposite()
        {
            var img = _viewModel.SelectedImage;
            if (img?.OriginalSource is not BitmapSource bmp) return null;

            int w = bmp.PixelWidth;
            int h = bmp.PixelHeight;

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                // 原图
                dc.DrawImage(img.DisplaySource, new Rect(0, 0, w, h));

                // 马赛克层
                if (img.MosaicBitmap is WriteableBitmap mosaic)
                    dc.DrawImage(mosaic, new Rect(0, 0, mosaic.PixelWidth, mosaic.PixelHeight));

                // 笔迹
                foreach (var stroke in img.Strokes)
                    stroke.Draw(dc);

                // 形状
                foreach (var shape in img.Shapes)
                {
                    var pen = new Pen(shape.Stroke, shape.StrokeThickness);
                    if (shape is Rectangle r)
                    {
                        dc.DrawRectangle((Brush)r.Fill, pen,
                            new Rect(Canvas.GetLeft(r), Canvas.GetTop(r), r.Width, r.Height));
                    }
                    else if (shape is Ellipse e)
                    {
                        dc.DrawEllipse((Brush)e.Fill, pen,
                            new Point(Canvas.GetLeft(e) + e.Width / 2, Canvas.GetTop(e) + e.Height / 2),
                            e.Width / 2, e.Height / 2);
                    }
                    else if (shape is Path p)
                    {
                        dc.DrawGeometry((Brush)p.Fill, pen, p.Data);
                    }
                }
            }

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }
    }

    // 系统原生方法：文件关联变更后刷新图标/关联
    internal static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        public static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
    }
}