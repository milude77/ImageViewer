using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ImageViewer.ViewModels
{
    public partial class ImageItem: ObservableObject
    {
        [ObservableProperty] private string filePath = "";
        [ObservableProperty] private string fileName = "";

        [ObservableProperty] private ImageSource? thumbnail;
        [ObservableProperty] private ImageSource? displaySource;
        [ObservableProperty] private BitmapSource? originalSource;

        [ObservableProperty] private Matrix matrix;
        [ObservableProperty] private bool isGrayMode;
        [ObservableProperty] private BitmapSource? samplingBitmap;
        [ObservableProperty] private BitmapSource? graySource;
        [ObservableProperty] private double imageViewWidth;
        [ObservableProperty] private double imageViewHeight;
        [ObservableProperty] private double initScale;

        // 马赛克位图
        [ObservableProperty] private WriteableBitmap? mosaicBitmap;
    }
}
