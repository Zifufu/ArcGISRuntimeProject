# ArcGIS Runtime SDK for .NET 地质图系统

## 项目概述

GIS 实习 **Option 2 — ArcGIS Engine 二次开发** 的现代化实现。

由于 ArcGIS Engine 10.1 (2012) 不兼容 Windows 11 + VS2026，本项目改用 **ArcGIS Maps SDK for .NET 300.0.0**（Esri 官方推荐的 AE 继任者），基于 **WPF (.NET 8)** 开发，覆盖大纲全部 8 项实习内容。

## 技术栈

| 项目 | 版本 |
|------|------|
| .NET | 8.0 (LTS) |
| UI 框架 | WPF (Windows Presentation Foundation) |
| GIS SDK | Esri ArcGIS Maps SDK for .NET 300.0.0 |
| NuGet 包 | `Esri.ArcGISRuntime.WPF` |
| IDE | Visual Studio 2026 (v18) |

## 快速开始

### 无需复杂环境配置！

```powershell
# 1. NuGet 包已配置，直接还原：
cd C:\2026GIS开发暑期实习\ArcGISRuntimeProject\AEGISExercise
dotnet restore

# 2. 编译：
dotnet build

# 3. 运行：
dotnet run
```

或在 Visual Studio 中打开 `AEGISExercise.sln`，按 F5 运行。

## 项目结构

```
ArcGISRuntimeProject/
├── AEGISExercise.sln
├── global.json
├── README.md
└── AEGISExercise/
    ├── AEGISExercise.csproj     ← 项目文件 (net8.0-windows, WPF)
    ├── App.xaml / App.xaml.cs   ← 应用入口 + ArcGIS Runtime 初始化
    ├── MainWindow.xaml          ← 主窗口布局 (XAML)
    ├── MainWindow.xaml.cs       ← 主窗口逻辑 (实习1~6)
    ├── SymbologyWindow.xaml     ← 符号选择器布局 (实习7)
    ├── SymbologyWindow.xaml.cs  ← 符号选择器逻辑 (实习7)
    ├── AttributeTableWindow.xaml    ← 属性表布局 (实习8)
    └── AttributeTableWindow.xaml.cs ← 属性表逻辑 (实习8)
```

## 实习内容对照

| 实习 | 功能 | 实现方式 |
|------|------|----------|
| **1** | 工程建立 + 地图浏览 | `App.xaml.cs` 初始化 Runtime + MapView 控件 |
| **2** | 菜单 + 工具栏 | WPF Menu + ToolBar (XAML)，自定义放大/缩小/漫游/全图/识别/测量按钮 |
| **3** | 地图/布局同步 | 第二 MapView 联动 + 鹰眼 (Runtime SDK 无 PageLayout) |
| **4** | 状态栏 | StatusBar 显示当前工具 + 鼠标坐标(X,Y) + 地图比例尺(1:N) |
| **5** | 鹰眼 | 第二 MapView + GraphicsOverlay 红色范围框 + 点击/拖拽跳转 |
| **6** | 右键菜单 | TreeView 右键(ContextMenu) + MapView 右键 + 图层管理 |
| **7** | 符号选择器 | SymbologyWindow: 颜色/样式/线宽/大小选择 + 实时预览 + 应用渲染 |
| **8** | 属性表 | AttributeTableWindow: WPF DataGrid + 搜索 + 导出CSV + 双击缩放 |

## 与 ArcGIS Engine 的差异说明

| ArcGIS Engine 10.1 | ArcGIS Runtime 300.0.0 | 说明 |
|------|------|------|
| ActiveX 控件 (COM 注册) | 原生 .NET 控件 | 无需 COM 注册 |
| MapControl | MapView | API 更现代化 |
| TOCControl (内置图层树) | TreeView (自定义) | 更灵活, 需手写 |
| ToolbarControl (内置工具) | ToolBar (自定义按钮) | 需手写逻辑但可理解原理 |
| PageLayoutControl | 无直接替代 | 用鹰眼 + 导出实现相似效果 |
| GAC 程序集引用 | NuGet 包引用 | 依赖管理更简单 |
| 仅 32 位 (x86) | 64 位 (x64) 支持 | 性能更好 |
| VS2010 | VS2022/2026 | 现代 IDE |

## 更新日志

### 2026-07-29: 多项修复

- **底图切换**: 从 ArcGIS 在线底图改为 OpenStreetMap（免费，无需 API Key）
- **`Already owned` 修复**: 同一图层不再重复添加到鹰眼地图，避免报错
- **属性表修复**: 修复字段名与别名不一致导致的 "Column does not belong to table" 错误
- **配套文件验证**: 加载前自动检查 `.shx` 和 `.dbf` 是否存在，缺失时给出明确提示
- **自动修复 .dbf**: 当仅缺少 `.dbf` 时，自动生成最小空属性表，使 shapefile 可正常加载
- **示例数据**: 项目中包含完整的「山东」shapefile 用于测试
- **符号优化**: 面图层改为橙色半透明，在 OSM 底图上更醒目

## 加载数据

程序启动后，**文件 → 添加 Shapefile** 可以加载本地矢量数据（点/线/面）。

> ⚠️ **重要**: Shapefile 是一个文件集合，必须包含 `.shp`、`.shx`、`.dbf` 三个文件
> 在同一目录下才能加载。如果缺少 `.dbf`，程序会提示是否自动生成空属性表。

支持加载 Shapefile (.shp) 文件，加载后自动：
- 添加到地图显示
- 添加到图层树（可勾选显隐、右键操作）
- 缩放到图层范围
- 同步鹰眼视图

### 示例数据

项目中包含 `山东.shp` 完整数据集（含 `.shp`、`.shx`、`.dbf`、`.prj`），可用于测试。

更多省份数据位于: `C:\Users\28758\Desktop\gis\全国地质灾害空间分布shp\全国地质灾害shp\`

**完整可用省份**（含 .dbf）：内蒙古、北京、吉林、天津、宁夏、山东、江苏、河北、海南、青海、黑龙江

**仅含几何**（缺 .dbf，启动时选择自动生成空属性表即可）：安徽、四川、广东、广西、新疆、云南、山西 等

## 在线底图 (可选)

如需使用 ArcGIS 在线底图，在 `App.xaml.cs` 中添加 API Key：

```csharp
ArcGISRuntimeEnvironment.ApiKey = "YOUR_API_KEY";
```

免费 API Key 可在 [ArcGIS Developers](https://developers.arcgis.com/) 注册获取。
