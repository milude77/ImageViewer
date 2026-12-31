using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageViewer.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using DrawingPoint = System.Drawing.Point;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace ImageViewer.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly IFilePicker _filePicker;

        private readonly string fileTypeFilter = "Image Files (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|All Files (*.*)|*.*";
        public MainViewModel(IFilePicker filePicker)
        {
            _filePicker = filePicker;
        }

        public ObservableCollection<ImageItem> Images { get; } = new();

        [ObservableProperty]
        private ImageItem? selectedImage;

        [ObservableProperty]
        private string fileName = "未选择图片";

        //异步打开图片文件
        [RelayCommand]
        private async Task OpenAsyncImage()
        {
            string[]? files = _filePicker.PickFiles(
                fileTypeFilter
            );
            if (files is null || files.Length == 0)
            {
                return;    
            }

            try
            {
                foreach(var file in files)
                {
                    // 阻止重复打开同一文件）
                    if (Images.Any(i => string.Equals(
                            Path.GetFullPath(i.FilePath),
                            Path.GetFullPath(file),
                            StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    var item = await LoadImageAsync(file);
                    if (item is not null)
                    {
                        Images.Add(item);
                    }
                }

                if (SelectedImage is null && Images.Count > 0)
                {
                    SelectedImage = Images[^1];
                }
            }
            catch(Exception ex)
            {
                FileName = "加载图片失败: " + ex.Message;
            }
        }

        public async Task<ImageItem?> LoadImageAsync(string filePath)
        {
            try
            {
                var original = await Task.Run(() =>
                {
                    using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    var bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.StreamSource = stream;
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.EndInit();
                    bitmapImage.Freeze();
                    return bitmapImage;
                });

                var thumb = await Task.Run(() => LoadThumbnail(filePath));
                var item = new ImageItem
                {
                    FilePath = filePath,
                    FileName = Path.GetFileName(filePath),
                    OriginalSource = original,
                    DisplaySource = original,
                    Thumbnail = thumb,
                    ImageViewWidth = original.PixelWidth,
                    ImageViewHeight = original.PixelHeight
                };

                ComputeInitialScale(item);

                return item;

            }
            catch (Exception ex)
            {

                FileName = "加载图片失败: " + ex.Message;
                return null;
            }
        }

        //图片初始缩放比例
        private void ComputeInitialScale(ImageItem value)
        {
            if (value?.OriginalSource is not BitmapSource bmp) return;
            if (_originBorderWidth <= 0 || _originBorderHeight <= 0) return;
            if (bmp.PixelWidth <= 0 || bmp.PixelHeight <= 0) return;

            double scaleW = _originBorderWidth / bmp.PixelWidth;
            double scaleH = _originBorderHeight / bmp.PixelHeight;

            double initScale = Math.Min(scaleW, scaleH);
            initScale = Math.Min(initScale, 1.0);

            value.InitScale = initScale;
            value.Matrix = new Matrix(initScale, 0, 0, initScale, 0, 0);
        }

        //获取缩略图
        private static BitmapSource LoadThumbnail(string filePath)
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.StreamSource = stream;
            bi.DecodePixelWidth = 120;            
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        //保存图片
        [RelayCommand]
        private async Task SaveImage()
        {
            if (SelectedImage is null) return;
            if (string.IsNullOrEmpty(SelectedImage.FilePath)) { await SaveAs(); return; }

            var composite = CompositeProvider?.Invoke();
            if (composite is null) { FileName = "无可保存图片"; return; }
            await WriteAsync(SelectedImage.FilePath, composite);
            
        }

        //图片另存为
        [RelayCommand]
        private async Task SaveAs()
        {
            string? suggested = string.IsNullOrEmpty(SelectedImage?.FilePath) ? null : Path.GetFileName(SelectedImage?.FilePath);
            string? path = _filePicker.PickSaveFile(fileTypeFilter, suggested);
            if (path is null) return;

            var composite = CompositeProvider?.Invoke();
            if (composite is null) { FileName = "无可保存图片"; return; }
            if (await WriteAsync(path, composite)) { FileName = Path.GetFileName(path); }
        }

        //异步写入图片到指定路径
        private async Task<bool> WriteAsync(string path, BitmapSource? composite)
        {
            if (composite is null) { FileName = "无可保存图片"; return false; }
            try
            {
                await Task.Run(() =>
                {
                    try
                    {
                        BitmapEncoder encoder = CreateEncoder(path);
                        encoder.Frames.Add(BitmapFrame.Create(composite));
                        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
                        encoder.Save(stream);
                    }
                    catch(Exception ex)
                    {
                        FileName = "保存失败" + ex.Message;
                    }
                });
                FileName = "保存成功: " + Path.GetFileName(path);
                return true;
            }
            catch(Exception ex)
            {
                FileName = "保存失败: " + ex.Message;
                return false;
            }
        }

        // 图片平移
        public void Translate(double dx, double dy)
        {
            if (Current is not ImageItem img) return;
            Matrix m = img.Matrix;
            m.Translate(dx, dy);
            img.Matrix = m;
        }

        // 以鼠标坐标为中心进行图片缩放
        private const double MinScale = 0.1;
        private const double MaxScale = 8.0;
        public void ZoomAt(Point center, double k) 
        {
            if (Current is not ImageItem img) return;
            double current = CurrentScale();
            if ( current < 1e-9 ) return;

            double target = Math.Clamp(current * k, MinScale, MaxScale);
            double actualK = target / current;
            if (Math.Abs(actualK - 1.0) < 1e-9) return;

            Matrix m = img.Matrix;
            m.ScaleAt(actualK, actualK, center.X, center.Y);
            img.Matrix = m;
            OnPropertyChanged(nameof(ZoomText));
        }

        //获取图片缩放比例
        public double CurrentScale() 
        {
            if (SelectedImage is null) return 0.0;
            return Math.Sqrt(SelectedImage.Matrix.M11 * SelectedImage.Matrix.M11 + SelectedImage.Matrix.M12 * SelectedImage.Matrix.M12);
        } 
            
        public string ZoomText => $"缩放比例: {CurrentScale() * 100:F0}%";

        //顺时针旋转90度
        public void RotateAt(Point center, double angle)
        {
            if (Current is not ImageItem img) return;
            Matrix m = img.Matrix;
            m.RotateAt(angle, center.X, center.Y);
            img.Matrix = m;
            OnPropertyChanged(nameof(ZoomText));
        }

        //水平翻转
        public void FlipHorizontal(Point center)
        {
            if (Current is not ImageItem img) return;
            Matrix m = img.Matrix;
            m.ScaleAt(-1, 1, center.X, center.Y);
            img.Matrix = m;
            OnPropertyChanged(nameof(ZoomText));
        }

        //垂直翻转
        public void FlipVertical(Point center)
        {
            if (Current is not ImageItem img) return;
            Matrix m = img.Matrix;
            m.ScaleAt(1, -1, center.X, center.Y);
            img.Matrix = m;
            OnPropertyChanged(nameof(ZoomText));
        }

        //重置图片
        [RelayCommand]
        public async Task ResetMatrix()
        {
            if (SelectedImage is null) return;
            SelectedImage.Matrix = new Matrix(SelectedImage.InitScale, 0, 0, SelectedImage.InitScale, 0, 0); //重置矩阵
            SelectedImage.IsGrayMode= false; //重置灰度
            SelectedImage.DisplaySource = SelectedImage.OriginalSource;
            if (SelectedImage.OriginalSource is BitmapSource origin)
            {
                var bmp = await PrepareSamplerAsync(origin);
                if (bmp is not null && SelectedImage is ImageItem img) img.SamplingBitmap = bmp;
            }
            OnPropertyChanged(nameof(ZoomText));
        }


        //根据文件扩展名创建对应的BitmapEncoder
        private static BitmapEncoder CreateEncoder(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => new JpegBitmapEncoder(),
            ".bmp" => new BmpBitmapEncoder(),
            ".png" => new PngBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        [ObservableProperty]
        private bool isSamplingBusy;

        [ObservableProperty]
        private bool isSamplingReady;

        [ObservableProperty]
        private bool isMouseInImageView;

        [ObservableProperty]
        private Color brushColor = Colors.Red;

        [ObservableProperty]
        private double brushSize = 3.0;


        // 异步将图片转为bitmap模式
        private async Task<BitmapSource?> PrepareSamplerAsync(BitmapSource source)
        {
            IsSamplingReady = false;
            PixelColor = default;
            IsSamplingBusy = true;
            try
            {
                var bmp = await Task.Run(() =>
                {
                    int w = source.PixelWidth;
                    int h = source.PixelHeight;
                    int stride = w * 4;
                    byte[] pixels = new byte[stride * h];

                    var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                    converted.CopyPixels(pixels, stride, 0);
                    var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
                    bmp.Freeze();
                    return bmp;
                });
                IsSamplingReady = true;
                return bmp;
            }
            catch(Exception ex)
            {
                FileName = "采样失败: " + ex.Message;
                return null;
            }
            finally
            {
                IsSamplingBusy = false;
            }
        }

        //尝试读取已转化的图片中的像素信息
        private readonly byte[] _pixelBytes = new byte[4];
        public bool TryGetPixelInfo(int x, int y, out Color color)
        {
            color = default;
            if (SelectedImage is null || SelectedImage is not ImageItem) return false;
            BitmapSource? bitmap = SelectedImage.SamplingBitmap;
            if (bitmap is null) return false;
            if (x < 0 || x >= bitmap.PixelWidth || y < 0 || y >= bitmap.PixelHeight) return false;

            
            bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), _pixelBytes, 4, 0);
            color = Color.FromArgb(_pixelBytes[3], _pixelBytes[2], _pixelBytes[1], _pixelBytes[0]);

            return true;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PixelInfo))]
        [NotifyPropertyChangedFor(nameof(PixelGrayInfo))]
        //鼠标坐标像素rgb信息
        private Color _pixelColor;

        public void PickColorAt(int x, int y)
        {
            if (TryGetPixelInfo(x, y, out Color color))
            {
                PixelColor = color;
            }
        }

        //鼠标移出ImageView区域后，清除rgb信息
        public void ClearRGBInfo()
        {
            PixelColor = default;
            IsMouseInImageView = false;
        }

        // 获取r,g,b三条信息
        public string PixelInfo => $"R:{_pixelColor.R} G:{_pixelColor.G} B:{_pixelColor.B}  #{_pixelColor.R:X2}{_pixelColor.G:X2}{_pixelColor.B:X2}";

        // 获取像素灰度信息
        public string PixelGrayInfo => $"灰度:{(int)(0.299 * _pixelColor.R + 0.587 * _pixelColor.G + 0.114 * _pixelColor.B)}";

        [RelayCommand]
        public async Task ToggleGray()
        {

            if (SelectedImage is not ImageItem img || img.OriginalSource is not BitmapSource origin) return;

            if (!img.IsGrayMode)
            {
                img.GraySource ??= await Task.Run(() => ToGray(origin));
                img.DisplaySource = img.GraySource;
                img.IsGrayMode = true;
                var bmp = await PrepareSamplerAsync(img.GraySource);
                if (bmp is not null) img.SamplingBitmap = bmp;

            }
            else
            {
                img.DisplaySource = img.OriginalSource;
                img.IsGrayMode = false;
                var bmp = await PrepareSamplerAsync(img.OriginalSource!);
                if (bmp is not null) img.SamplingBitmap = bmp;
            }

        }

        private static BitmapSource ToGray(BitmapSource origin)
        {
            int w = origin.PixelWidth;
            int h = origin.PixelHeight;
            int stride = (w + 3) / 4 * 4;
            byte[] pixels = new byte[stride * h];

            var converted = new FormatConvertedBitmap(origin, PixelFormats.Gray8, null, 0);
            converted.CopyPixels(pixels, stride, 0);

            var gary = BitmapSource.Create(w, h, origin.DpiX, origin.DpiY, PixelFormats.Gray8, null, pixels, stride);
            gary.Freeze();
            return gary;
        }

        partial void OnSelectedImageChanged(ImageItem? value)
        {
            FileName = value?.FileName ?? "未选择图片";

            PixelColor = default;
            IsSamplingReady = false;

            if (value?.DisplaySource is BitmapSource src)
            {
                _ = LoadSamplerAsync(value, src);
            }
            ImageChangedBorderChange();
            OnPropertyChanged(nameof(ZoomText));
        }

        public System.Windows.Shapes.Path BuildArrow(Point from, Point to, Brush stroke, double thickness)
        {
            var wing = VectorComputation.ArrowVectorComputation(from, to, thickness);

            var geo = new PathGeometry();
            var mainFig = new PathFigure { StartPoint = from, IsClosed = false };
            mainFig.Segments.Add(new LineSegment(to, true));

            geo.Figures.Add(mainFig);

            var headFig = new PathFigure { StartPoint = to, IsClosed = true };
            headFig.Segments.Add(new PolyLineSegment(new[] { wing[0], wing[1] }, true));
            geo.Figures.Add(headFig);

            return new System.Windows.Shapes.Path { Data = geo, Stroke = stroke, StrokeThickness = thickness, Fill = stroke };
        }

        private async Task LoadSamplerAsync(ImageItem img, BitmapSource source)
        {
            var bmp = await PrepareSamplerAsync(source);
            if (bmp is null) return;

            // 防竞态：采样期间用户又切了图，就丢弃，不写错对象
            if (ReferenceEquals(SelectedImage, img))
            {
                img.SamplingBitmap = bmp;
            }

        }

        [ObservableProperty]
        private bool isEditing;

        [RelayCommand]
        private void EnterEdit() => IsEditing = true;

        [RelayCommand]
        public void ExitEdit() => IsEditing = false;


        public event Action? ExitRequested;
        [RelayCommand]
        private async Task OnExitClick()
        {
            ExitRequested?.Invoke();
        }

        private ImageItem? Current => SelectedImage;

        //这是一块写[ObservableObject]和[NotifyPropertyChangedFor]的区域
        [ObservableProperty]
        private int _count;

        [RelayCommand]
        private void Add()
        {
            Count++;
        }

        [ObservableProperty]
        private double currendBorderWidth;
        [ObservableProperty]
        private double currendBorderHeight;

        [ObservableProperty]
        private double imageViewWidth;
        [ObservableProperty]
        private double imageViewHeight;

        private double _originBorderWidth;
        private double _originBorderHeight;

        public void BorderSizeChange(double width, double height)
        {
            CurrendBorderWidth = Math.Max(width, SelectedImage?.ImageViewWidth ?? 0);
            CurrendBorderHeight = Math.Max(height, SelectedImage?.ImageViewHeight ?? 0);
            _originBorderWidth = width;
            _originBorderHeight = height;
        }

        private void ImageChangedBorderChange()
        {
            CurrendBorderWidth = Math.Max(_originBorderWidth, SelectedImage?.ImageViewWidth ?? 0);
            CurrendBorderHeight = Math.Max(_originBorderHeight, SelectedImage?.ImageViewHeight ?? 0);
        }

        public Func<BitmapSource?>? CompositeProvider { get; set; }

        /*   public int Count
            {
                get => _count;
                private set
                {
                    if (_count == value) return;
                    _count = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
                }
            }

            public ICommand AddCommand { get; }

            public Func<bool> AwalyTrueFunc = () => true;
            public void Add()
            {
                Count++;
            }

            public event PropertyChangedEventHandler? PropertyChanged;
        */
    }
}
