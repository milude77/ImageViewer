# ImageViewer 图片查看与编辑工具

一个基于 **C# / WPF + MVVM** 的桌面图片查看器与轻量编辑器，集成了图片浏览、缩放/旋转/翻转、灰度转换、像素取色、手绘标注、图形绘制（矩形/圆形/箭头）以及一个自绘的 HSV 取色器。项目同时也是学习 WPF 绑定、依赖属性、MVVM 模式与像素级图像处理的实践工程。

## 技术栈

| 类别 | 选型 |
|------|------|
| 运行框架 | .NET 10.0 (net10.0-windows) |
| UI 框架 | WPF |
| MVVM | CommunityToolkit.Mvvm 8.4.2 |
| 图标库 | MahApps.Metro.IconPacks 6.2.1 |

## 功能特性

### 图片浏览与管理
- 多图打开、缩略图列表浏览，双击缩略图进入编辑模式
- 选中图片大图预览（棋盘格透明背景）
- 状态栏显示缩放比例、像素 RGB / 灰度信息

### 图像变换
- 鼠标滚轮以光标为中心缩放
- 鼠标拖拽平移
- 顺时针 / 逆时针旋转 90°
- 水平 / 垂直翻转
- 彩色 / 灰度切换
- 双击或点击「重置」恢复原始状态

### 编辑工具（进入编辑模式后可用）
- **画笔 / 橡皮擦**：基于 `InkCanvas`
- **矩形 / 圆形**：基于 `Canvas` 框选绘制
- **箭头**：基于向量计算的自定义 `Path` 绘制
- **吸管**：拾取图片像素颜色

### HSV 取色器（自绘控件）
- 色相环 + 饱和度/明度方块，两个区域可拖拽取色
- 色相/饱和度/明度滑块
- 实时显示选中颜色与十六进制值
- 画笔粗细调节

## 项目结构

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

## 架构设计

### MVVM 分层
- **View**：`MainWindow`、`ColorPickerControl`
- **ViewModel**：`MainViewModel`、`ColorPickerViewModel`、`ImageItem`
- **Model/Service**：`FilePicker`、`ColorConverter`、`VectorComputation`

使用 CommunityToolkit.Mvvm 的 `[ObservableProperty]`、`[RelayCommand]`、`[NotifyPropertyChangedFor]` 等源生成特性，大幅减少样板代码。

### 关键设计点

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

- `ColorPickerControl` 对外暴露 `SelectedColor`、`BrushSize` 两个依赖属性，通过 `DependencyProperty.Register` 注册，并使用 `BindsTwoWayByDefault` 让外部绑定默认双向。
- 内部订阅 `ColorPickerViewModel` 的 `PropertyChanged`，把计算属性值桥接到依赖属性上。

**2. 图像变换（矩阵）**

图片的缩放、平移、旋转、翻转统一通过一个 `Matrix` 完成，绑定到 `Image` 的 `MatrixTransform`。`ZoomAt` 以鼠标位置为中心缩放，`CurrentScale` 通过矩阵元素计算当前缩放比。

**3. 像素级取色**

- 图片被异步转换为 `Bgra32` 格式的 `BitmapSource`（`SamplingBitmap`），避免 UI 线程阻塞。
- 鼠标移动时通过 `CopyPixels` 读取单像素颜色，展示 RGB 与灰度值。
- 灰度图与原始图分别缓存（`GraySource` / `OriginalSource`），切换时复用。

**4. 自定义 HSV 取色器**

- 色相环、饱和度/明度方块均由代码逐像素生成位图（`ColorConverter.CreateHueRing` / `CreateSatValueSquare`）。
- `Hue` / `Saturation` / `Value` 与 `Red` / `Green` / `Blue` 通过 `_syncing` 标志避免双向同步死循环。
- 指示器圆点位置由 `HueIndicatorX/Y`、`SatValIndicatorX/Y` 只读计算属性提供。

## 运行方式

```bash
# 需要 .NET 10 SDK
dotnet run
```

或直接用 Visual Studio 打开 `ImageViewer.slnx` 运行。

## 学习要点

这个项目适合学习以下 WPF / MVVM 概念：

- `[ObservableProperty]` 源生成与 `INotifyPropertyChanged`
- 依赖属性（DependencyProperty）与绑定（Binding）机制
- `MatrixTransform` 图像变换
- `BitmapSource` 像素级处理与 `Freeze()` 跨线程优化
- `InkCanvas` 手绘与 `Canvas` 图形绘制
- 手写 `ICommand`（`RelayCommand`）理解命令系统

## 说明

本项目为个人学习练习，代码中包含一些刻意保留的探索痕迹（如手写的 `RelayCommand`、`VectorComputation` 中的历史注释等），便于理解底层实现原理。

## 开源协议

本项目采用 [MIT License](./LICENSE) 开源协议，可自由使用、修改与分发，但需保留版权声明与许可声明。
