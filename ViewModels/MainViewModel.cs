using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageViewer.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Point = System.Windows.Point;
using DrawingPoint = System.Drawing.Point;
using Color = System.Windows.Media.Color;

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

        [ObservableProperty]
        private string fileName = "未选择图片";

        [ObservableProperty]
        private ImageSource? imageSource;

        [ObservableProperty]
        private string? currentFilePath;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ZoomText))]
        private Matrix imageMatrix;


        //异步打开图片文件
        [RelayCommand]
        private async Task OpenAsyncImage()
        {
            string? filePath = _filePicker.PickFile(
                fileTypeFilter
            );
            if (filePath is null)
            {
                return;    
            }

            try
            {
                ImageSource = await Task.Run(() =>
                {
                    var bitmapImage = new BitmapImage();
                    bitmapImage.BeginInit();
                    bitmapImage.UriSource = new Uri(filePath);
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                    bitmapImage.EndInit();
                    bitmapImage.Freeze(); // Freeze the image to make it cross-thread accessible
                    return bitmapImage as ImageSource;
                });

                FileName = Path.GetFileName(filePath);
                ResetZoom();
                DisplaySource = ImageSource;
                IsGrayMode = false;
                _graySource = null;
                if (ImageSource is BitmapSource loading)
                {
                    await PrepareSamplerAsync(loading);
                }
            }
            catch(Exception ex)
            {
                FileName = "加载图片失败: " + ex.Message;
            }
        }

        //保存图片
        [RelayCommand]
        private async Task SaveImage()
        {
            if (string.IsNullOrEmpty(CurrentFilePath))
            {
                await SaveAs();
                return;
            }
            await WriteAsync(CurrentFilePath);
        }

        //图片另存为
        [RelayCommand]
        private async Task SaveAs()
        {
            string? suggested = string.IsNullOrEmpty(CurrentFilePath) ? null : Path.GetFileName(CurrentFilePath);

            string? path = _filePicker.PickSaveFile(
                fileTypeFilter,
                suggested
            );

            if (path is null) return;
            if (await WriteAsync(path))
            {
                CurrentFilePath = path;
                FileName = Path.GetFileName(path);
            }
        }

        //异步写入图片到指定路径
        private async Task<bool> WriteAsync(string path)
        {
            if (ImageSource is not BitmapSource bitmap)
            {
                FileName = "无可保存图片";
                return false;
            }
            try
            {
                await Task.Run(() =>
                {
                    BitmapEncoder encoder = CreateEncoder(path);
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
                    encoder.Save(stream);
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
            Matrix m = ImageMatrix;
            m.Translate(dx, dy);
            ImageMatrix = m;
        }

        // 以鼠标坐标为中心进行图片缩放
        private const double MinScale = 0.1;
        private const double MaxScale = 8.0;
        public void ZoomAt(Point center, double k) 
        {
            double current = CurrentScale;
            if ( current < 1e-9 ) return;

            double target = Math.Clamp(current * k, MinScale, MaxScale);
            double actualK = target / current;
            if (Math.Abs(actualK - 1.0) < 1e-9) return;

            Matrix m = ImageMatrix;
            m.ScaleAt(actualK, actualK, center.X, center.Y);
            ImageMatrix = m;
        }

        //获取图片缩放比例
        public double CurrentScale => Math.Sqrt(ImageMatrix.M11 * ImageMatrix.M11 + ImageMatrix.M12 * ImageMatrix.M12);
        public string ZoomText => $"缩放比例: {CurrentScale * 100:F0}%";

        //顺时针旋转90度
        public void RotateAt(Point center, double angle)
        {
            Matrix m = ImageMatrix;
            m.RotateAt(angle, center.X, center.Y);
            ImageMatrix = m;
        }

        //水平翻转
        public void FlipHorizontal(Point center)
        {
            Matrix m = ImageMatrix;
            m.ScaleAt(-1, 1, center.X, center.Y);
            ImageMatrix = m;
        }

        //垂直翻转
        public void FlipVertical(Point center)
        {
            Matrix m = ImageMatrix;
            m.ScaleAt(1, -1, center.X, center.Y);
            ImageMatrix = m;
        }

        //重置图片
        [RelayCommand]
        public async void ResetMatrix()
        {
            ImageMatrix = Matrix.Identity; //重置矩阵
            DisplaySource = ImageSource;
            if (ImageSource is BitmapSource origin)
            {
                await PrepareSamplerAsync(origin);
            }
            IsGrayMode = false;          //重置灰度
        }

        // 更换图片文件时重置矩阵
        public void ResetZoom()
        {
            ImageMatrix = Matrix.Identity;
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

        private BitmapSource? _samplingBitmap;

        // 异步将图片转为bitmap模式
        private async Task PrepareSamplerAsync(BitmapSource source)
        {
            _samplingBitmap = null;
            IsSamplingReady = false;
            IsSamplingBusy = true;
            try
            {
                _samplingBitmap = await Task.Run(() =>
                {
                    var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                    converted.Freeze();
                    return (BitmapSource)converted;
                });
                IsSamplingReady = true;
            }
            catch(Exception ex)
            {
                FileName = "采样失败: " + ex.Message;
            }
            finally
            {
                IsSamplingBusy = false;
            }
        }

        //尝试读取已转化的图片中的像素信息
        public bool TryGetPixelInfo(int x, int y, out Color color)
        {
            color = default;
            BitmapSource? bitmap = _samplingBitmap;
            if (bitmap is null) return false;
            if (x < 0 || x >= _samplingBitmap.PixelWidth || y < 0 || y >= _samplingBitmap.PixelHeight) return false;

            
            byte[] buffer = new byte[4];
            bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), buffer, 4, 0);
            color = Color.FromArgb(buffer[3], buffer[2], buffer[1], buffer[0]);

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

        // 获取r,g,b三条信息
        public string PixelInfo => $"R:{_pixelColor.R} G:{_pixelColor.G} B:{_pixelColor.B}  #{_pixelColor.R:X2}{_pixelColor.G:X2}{_pixelColor.B:X2}";

        // 获取像素灰度信息
        public string PixelGrayInfo => $"灰度:{(int)(0.299 * _pixelColor.R + 0.587 * _pixelColor.G + 0.114 * _pixelColor.B)}";

        // 彩色/灰色 模式切换
        [ObservableProperty]
        private ImageSource? displaySource; //ImageView显示的图片源
        private BitmapSource? _graySource; //灰度图片缓存

        [ObservableProperty]
        private bool isGrayMode;

        [RelayCommand]
        public async Task ToggleGray()
        {
            if (ImageSource is not BitmapSource origin) return;

            IsGrayMode = !IsGrayMode;

            if (IsGrayMode)
            {
                _graySource ??= await Task.Run(() => ToGray(origin));
                DisplaySource = _graySource;
                await PrepareSamplerAsync((BitmapSource)DisplaySource);
            }
            else
            {
                DisplaySource = origin;
                await PrepareSamplerAsync(origin);
            }

        }

        private static BitmapSource ToGray(BitmapSource origin)
        {
            var gary = new FormatConvertedBitmap(origin, PixelFormats.Gray8, null, 0);
            gary.Freeze();
            return gary;
        }

        [RelayCommand]
        private async Task OnExitClick()
        {
            return;
        }
    }
}
