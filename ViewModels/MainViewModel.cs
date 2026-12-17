using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageViewer.Services;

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
        public void ZoomAt(Point center, double k) 
        {
            Matrix m = ImageMatrix;
            m.ScaleAt(k, k, center.X, center.Y);
            ImageMatrix = m;
        }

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

        //重置图片矩阵
        public void ResetMatrix()
        {
            ImageMatrix = Matrix.Identity;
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

        //顺时针旋转90度
        

        [RelayCommand]
        private async Task OnExitClick()
        {
            return;
        }
    }
}
