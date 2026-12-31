<p align="center">
  <img src="Assets/app.ico" width="128" height="128" alt="ImageViewer · 应用图标" />
</p>

<h1 align="center">ImageViewer</h1>

<p align="center">一个轻量、优雅的桌面图片查看器与标注工具，查看、编辑、标注，一个窗口全搞定。</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green" alt="MIT License" /></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet" alt=".NET 10" />
  <img src="https://img.shields.io/badge/WPF-MVVM-blueviolet" alt="WPF MVVM" />
  <img src="https://img.shields.io/badge/CommunityToolkit.Mvvm-8.4.2-8A2BE2" alt="CommunityToolkit.Mvvm" />
</p>

<p align="center">
  <a href="https://github.com/milude77/ImageViewer/releases">下载</a> ·
  <a href="#-功能特性">功能特性</a> ·
  <a href="#-快速开始">快速开始</a> ·
  <a href="#-项目结构">项目结构</a>
</p>

## 简介

ImageViewer 是一个基于 **C# / WPF + MVVM** 的桌面图片查看器与轻量编辑器。它把图片浏览、缩放旋转、灰度转换、像素取色、手绘标注、图形绘制与一个自绘的 HSV 取色器揉进了一个干净的小窗口里。

> 这既是一个实用的小工具，也是一份学习 WPF 绑定、依赖属性、MVVM 模式与像素级图像处理的实践工程。

## 📷 界面预览

<p align="center">
  <img src="img/img1.png" width="480" alt="编辑界面" />
  <img src="img/img2.png" width="480" alt="初始界面" />
</p>

## ✨ 功能特性

### 🖼️ 图片浏览与管理
- 多图打开、缩略图列表浏览，双击缩略图进入编辑模式
- 选中图片大图预览，棋盘格透明背景一目了然
- 状态栏实时显示缩放比例、像素 RGB / 灰度信息

### 🔄 图像变换
- 鼠标滚轮以光标为中心缩放，想放大哪就放大哪
- 鼠标拖拽平移，拖动顺滑
- 顺时针 / 逆时针旋转 90°，水平 / 垂直翻转
- 彩色 / 灰度一键切换
- 双击或点击「重置」秒回原始状态

### ✏️ 编辑标注
- **画笔 / 橡皮擦**：基于 `InkCanvas` 的流畅手绘
- **矩形 / 圆形**：框选绘制，规整清晰
- **箭头**：基于向量计算的自定义 `Path`，指向精准
- **马赛克**：涂抹式打码，保护隐私一键搞定
- **吸管**：随处拾取图片像素颜色
- **撤销 / 重做**：误操作随时回退
- **保存合成**：标注图层一键烘焙进图片

### 🎨 HSV 取色器（自绘控件）
- 色相环 + 饱和度/明度方块，两处拖拽取色
- 色相 / 饱和度 / 明度三滑块微调
- 实时显示选中颜色与十六进制值
- 画笔粗细随心调节

## 🚀 快速开始

### 运行

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)：

```bash
dotnet run
```

或用 Visual Studio 打开 `ImageViewer.slnx` 直接运行。

### 下载安装包

前往 [Releases](https://github.com/milude77/ImageViewer/releases) 下载 `ImageViewer-<版本>-win-x64.zip`，解压后运行 `ImageViewer.exe` 即可。

## 🏗️ 技术栈

| 类别 | 选型 |
|------|------|
| 运行框架 | .NET 10.0 (`net10.0-windows`) |
| UI 框架 | WPF |
| MVVM | CommunityToolkit.Mvvm 8.4.2 |
| 图标库 | MahApps.Metro.IconPacks.Material 6.2.1 |

## 📁 项目结构

```
ImageViewer/
├── App.xaml / App.xaml.cs          # 应用入口、全局资源（棋盘格画刷）
├── MainWindow.xaml / .cs           # 主窗口：布局、事件、编辑工具交互
├── ColorPickerControl.xaml / .cs   # 自绘 HSV 取色器用户控件
├── ViewModels/
│   ├── MainViewModel.cs            # 主逻辑：打开/保存/变换/编辑状态
│   ├── ImageItem.cs                # 单张图片的数据模型（缩略图、矩阵、灰度等）
│   └── ColorPickerViewModel.cs     # 取色器逻辑：HSV/RGB 双向同步
└── Services/
    ├── IFilePicker.cs              # 文件选择抽象接口
    ├── FilePicker.cs               # 基于 Win32 对话框的实现
    ├── ColorConverter.cs           # HSV/RGB 转换 + 色相环/饱和度块位图生成
    ├── VectorComputation.cs        # 箭头向量计算
    └── RelayCommand.cs             # 手写 ICommand 实现（学习用）
```

## 🧩 架构设计

### MVVM 分层
- **View**：`MainWindow`、`ColorPickerControl`
- **ViewModel**：`MainViewModel`、`ColorPickerViewModel`、`ImageItem`
- **Model/Service**：`FilePicker`、`ColorConverter`、`VectorComputation`

使用 CommunityToolkit.Mvvm 的 `[ObservableProperty]`、`[RelayCommand]`、`[NotifyPropertyChangedFor]` 等源生成特性，大幅减少样板代码。

### 几个关键设计点

**1. 颜色绑定链路（三层接力）**

取色器的颜色通过三层传递到画笔：

```
ColorPickerViewModel.SelectedColor（只读计算属性）
    │ ① PropertyChanged 事件
    ▼
ColorPickerControl.SelectedColor（依赖属性，BindsTwoWayByDefault）
    │ ② XAML TwoWay 绑定
    ▼
MainViewModel.BrushColor
    │ ③ PropertyChanged 事件
    ▼
MainWindow.SetBrush（更新画笔）
```

**2. 图像变换（矩阵）**

图片的缩放、平移、旋转、翻转统一通过一个 `Matrix` 完成，绑定到 `Image` 的 `MatrixTransform`。`ZoomAt` 以鼠标位置为中心缩放，`CurrentScale` 通过矩阵元素计算当前缩放比。

**3. 像素级取色**

图片被异步转换为 `Bgra32` 格式的 `BitmapSource`（`SamplingBitmap`），避免 UI 线程阻塞；鼠标移动时通过 `CopyPixels` 读取单像素颜色。灰度图与原始图分别缓存（`GraySource` / `OriginalSource`），切换时复用。

**4. 自定义 HSV 取色器**

色相环、饱和度/明度方块均由代码逐像素生成位图；`Hue` / `Saturation` / `Value` 与 RGB 通过 `_syncing` 标志避免双向同步死循环。

## 📚 学习要点

这个项目适合学习以下 WPF / MVVM 概念：

- `[ObservableProperty]` 源生成与 `INotifyPropertyChanged`
- 依赖属性（DependencyProperty）与绑定（Binding）机制
- `MatrixTransform` 图像变换
- `BitmapSource` 像素级处理与 `Freeze()` 跨线程优化
- `InkCanvas` 手绘与 `Canvas` 图形绘制
- 手写 `ICommand`（`RelayCommand`）理解命令系统

## 📝 说明

本项目为个人学习练习，代码中包含一些刻意保留的探索痕迹（如手写的 `RelayCommand`、`VectorComputation` 中的历史注释等），便于理解底层实现原理。

## 开源协议

本项目采用 [MIT License](./LICENSE) 开源协议，可自由使用、修改与分发，但需保留版权声明与许可声明。
