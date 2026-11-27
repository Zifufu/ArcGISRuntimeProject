using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Esri.ArcGISRuntime.Data;
using Esri.ArcGISRuntime.Geometry;
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Symbology;
using Esri.ArcGISRuntime.UI;
using Esri.ArcGISRuntime.UI.Controls;
using DrawingColor = System.Drawing.Color;

namespace AEGISExercise;

/// <summary>
/// 主窗口 — 实习1~6 (ArcGIS Runtime SDK for .NET WPF)
/// </summary>
public partial class MainWindow : Window
{
    private GraphicsOverlay _overviewOverlay = null!;

    public MainWindow()
    {
        InitializeComponent();
        InitializeMap();
    }

    // ============================================================
    //  实习1: 初始化地图
    // ============================================================
    private void InitializeMap()
    {
        // 使用 OpenStreetMap 底图 (免费，无需 API Key)
        var osmLayer = new WebTiledLayer(
            "https://tile.openstreetmap.org/${level}/${col}/${row}.png");
        var basemap = new Basemap(osmLayer) { Name = "OpenStreetMap" };
        var map = new Map(basemap);
        mapViewMain.Map = map;

        // 鹰眼独立地图
        var osmOverview = new WebTiledLayer(
            "https://tile.openstreetmap.org/${level}/${col}/${row}.png");
        mapViewOverview.Map = new Map(new Basemap(osmOverview) { Name = "OSM Overview" });
        mapViewOverview.InteractionOptions = new MapViewInteractionOptions
        {
            IsPanEnabled = false, IsZoomEnabled = false, IsRotateEnabled = false
        };

        // 鹰眼范围框叠加层
        _overviewOverlay = new GraphicsOverlay();
        mapViewOverview.GraphicsOverlays.Add(_overviewOverlay);
    }

    // ============================================================
    //  实习2: 菜单 + 工具栏事件
    // ============================================================
    private async void OnAddShapefile(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        { Title = "添加 Shapefile", Filter = "Shapefile (*.shp)|*.shp" };
        if (dlg.ShowDialog() != true) return;

        var shpPath = dlg.FileName;
        try
        {
            // 1. 验证配套文件
            var missing = GetMissingCompanions(shpPath);
            if (missing.Count > 0)
            {
                // 尝试自动修复缺失的 .dbf
                if (missing.Contains(".dbf") && missing.Count == 1)
                {
                    var result = MessageBox.Show(
                        $"Shapefile 缺少 .dbf 属性文件。\n\n" +
                        $"是否自动生成空的属性表？\n" +
                        $"(将创建一个不含属性字段的表，仅显示几何图形)",
                        "缺少 .dbf 文件", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result == MessageBoxResult.Yes)
                    {
                        GenerateMinimalDbf(shpPath);
                        missing.Remove(".dbf");
                    }
                    else return;
                }

                if (missing.Count > 0)
                {
                    var baseDir = Path.GetDirectoryName(shpPath);
                    var baseName = Path.GetFileNameWithoutExtension(shpPath);
                    var missingList = string.Join("\n", missing.Select(f => $"  • {baseName}{f}"));
                    MessageBox.Show(
                        $"Shapefile 缺少以下配套文件:\n\n{missingList}\n\n" +
                        $"目录: {baseDir}\n\n" +
                        $"Shapefile 必须包含 .shp、.shx、.dbf 三个文件。\n" +
                        $"请确保所有配套文件在同一目录下。",
                        "配套文件缺失", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }

            // 2. 加载
            txtStatus.Text = $"正在加载: {Path.GetFileName(shpPath)}...";
            var table = await ShapefileFeatureTable.OpenAsync(shpPath);
            var layer = new FeatureLayer(table)
            {
                Name = Path.GetFileNameWithoutExtension(shpPath)
            };
            ApplyDefaultSymbol(layer, table.GeometryType);

            mapViewMain.Map!.OperationalLayers.Add(layer);
            // 注意: 鹰眼不添加业务图层，否则会报 "Object is already owned"
            // 鹰眼只需底图 + 范围框 GraphicsOverlay

            // 更新图层树
            var node = new TreeViewItem { Header = layer.Name, Tag = layer, IsSelected = true };
            treeViewLayers.Items.Add(node);

            if (layer.FullExtent != null)
            {
                await mapViewMain.SetViewpointGeometryAsync(layer.FullExtent, 50);
                txtStatus.Text = $"已加载: {layer.Name} ({table.NumberOfFeatures} 要素) " +
                    $"[{layer.FullExtent.XMin:F2}, {layer.FullExtent.YMin:F2} ~ {layer.FullExtent.XMax:F2}, {layer.FullExtent.YMax:F2}]";
            }
            else
            {
                txtStatus.Text = $"已加载: {layer.Name} ({table.NumberOfFeatures} 要素)";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载失败:\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// 检查 shapefile 缺失的配套文件 (.shx, .dbf)
    /// </summary>
    private static List<string> GetMissingCompanions(string shpPath)
    {
        var missing = new List<string>();
        var dir = Path.GetDirectoryName(shpPath) ?? ".";
        var baseName = Path.GetFileNameWithoutExtension(shpPath);

        foreach (var ext in new[] { ".shx", ".dbf" })
        {
            var path = Path.Combine(dir, baseName + ext);
            if (!File.Exists(path))
                missing.Add(ext);
        }
        return missing;
    }

    /// <summary>
    /// 为缺失 .dbf 的 shapefile 生成最小空属性表
    /// 通过读取 .shp 文件头获取要素数量，生成匹配记录数的空 DBF
    /// </summary>
    private static void GenerateMinimalDbf(string shpPath)
    {
        var dbfPath = Path.ChangeExtension(shpPath, ".dbf");

        // 从 .shp 读取要素数量
        int recordCount = 0;
        using (var fs = new FileStream(shpPath, FileMode.Open, FileAccess.Read))
        using (var br = new BinaryReader(fs))
        {
            // 跳过前 24 字节，读取 big-endian 文件长度
            fs.Seek(24, SeekOrigin.Begin);
            var fileLenWords = (uint)((br.ReadByte() << 24) | (br.ReadByte() << 16) |
                                       (br.ReadByte() << 8) | br.ReadByte());

            // 扫描记录来计数 (从字节 100 开始，每条记录 8 字节头 + 内容)
            fs.Seek(100, SeekOrigin.Begin);
            while (fs.Position + 8 <= fs.Length)
            {
                var recNum = (br.ReadByte() << 24) | (br.ReadByte() << 16) |
                             (br.ReadByte() << 8) | br.ReadByte();
                var recLen = (br.ReadByte() << 24) | (br.ReadByte() << 16) |
                             (br.ReadByte() << 8) | br.ReadByte();
                int contentBytes = recLen * 2;
                if (recNum == 0 || fs.Position + contentBytes > fs.Length) break;
                fs.Seek(contentBytes, SeekOrigin.Current);
                recordCount++;
            }
        }

        // 写入最小 DBF (无字段, 仅删除标记)
        using (var fs = new FileStream(dbfPath, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            // Header (32 bytes)
            bw.Write((byte)0x03);                    // Version (FoxBASE+/dBASE III)
            var today = DateTime.Today;
            bw.Write((byte)(today.Year - 1900));     // YY
            bw.Write((byte)today.Month);              // MM
            bw.Write((byte)today.Day);                // DD
            bw.Write((uint)recordCount);              // Number of records
            bw.Write((ushort)33);                     // Header size (32 + 0 fields + 1 terminator)
            bw.Write((ushort)1);                      // Record size (1 = deletion flag only)
            bw.Write(new byte[20]);                   // Reserved
            bw.Write((byte)0x0D);                     // Terminator

            // 为每条记录写入删除标记 (空格 = 未删除)
            for (int i = 0; i < recordCount; i++)
                bw.Write((byte)0x20);
        }
    }

    private void ApplyDefaultSymbol(FeatureLayer layer, GeometryType type)
    {
        Symbol sym = type switch
        {
            GeometryType.Polygon => new SimpleFillSymbol(SimpleFillSymbolStyle.Solid,
                DrawingColor.FromArgb(180, 255, 165, 0),  // 橙色半透明,更醒目
                new SimpleLineSymbol(SimpleLineSymbolStyle.Solid, DrawingColor.DarkOrange, 2)),
            GeometryType.Polyline => new SimpleLineSymbol(SimpleLineSymbolStyle.Solid, DrawingColor.Red, 2),
            GeometryType.Point => new SimpleMarkerSymbol(SimpleMarkerSymbolStyle.Circle, DrawingColor.Red, 10),
            _ => new SimpleMarkerSymbol(SimpleMarkerSymbolStyle.Circle, DrawingColor.Gray, 8)
        };
        layer.Renderer = new SimpleRenderer(sym);
    }

    private void OnZoomIn(object s, RoutedEventArgs e)
    { txtTool.Text = "工具: 放大"; _ = mapViewMain.SetViewpointScaleAsync(mapViewMain.MapScale * 0.5); }

    private void OnZoomOut(object s, RoutedEventArgs e)
    { txtTool.Text = "工具: 缩小"; _ = mapViewMain.SetViewpointScaleAsync(mapViewMain.MapScale * 2); }

    private void OnPan(object s, RoutedEventArgs e)
    {
        txtTool.Text = "工具: 漫游";
        mapViewMain.InteractionOptions = new MapViewInteractionOptions
        { IsPanEnabled = true, IsZoomEnabled = true, IsRotateEnabled = true };
    }

    private async void OnFullExtent(object s, RoutedEventArgs e)
    {
        txtTool.Text = "工具: 全图";
        Envelope? fullExt = null;
        foreach (var layer in mapViewMain.Map!.OperationalLayers)
        {
            if (layer.FullExtent != null)
                fullExt = (fullExt?.Union(layer.FullExtent) as Envelope) ?? layer.FullExtent;
        }
        if (fullExt != null) await mapViewMain.SetViewpointGeometryAsync(fullExt, 50);
    }

    private void OnRefresh(object s, RoutedEventArgs e) { txtStatus.Text = "Refresh not available in SDK 300"; }

    private async void OnExportImage(object s, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Title = "导出图片", Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var img = await mapViewMain.ExportImageAsync();
            using var encoded = await img.GetEncodedBufferAsync();
            using var fs = File.Create(dlg.FileName);
            await encoded.CopyToAsync(fs);
            txtStatus.Text = $"已导出: {dlg.FileName}";
            MessageBox.Show("导出成功!", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"导出失败:\n{ex.Message}", "错误"); }
    }

    private async void OnIdentifyTool(object s, RoutedEventArgs e)
    {
        txtTool.Text = "工具: 识别";
        txtStatus.Text = "请在地图上点击要识别的要素";
        // 识别由 OnMapTapped 处理
        _identifyMode = true;
    }

    private void OnMeasure(object s, RoutedEventArgs e)
    {
        txtTool.Text = "工具: 测量";
        txtStatus.Text = "点击地图查看坐标";
        _measureMode = true;
    }

    private void OnOpenSymbology(object s, RoutedEventArgs e) => OpenSymbology();
    private void OnOpenAttrTable(object s, RoutedEventArgs e) => OpenAttributeTable();
    private void OnExit(object s, RoutedEventArgs e) => Application.Current.Shutdown();

    private void OnAbout(object s, RoutedEventArgs e)
    {
        MessageBox.Show(
            "ArcGIS Runtime 地质图系统\n" +
            "GIS 实习 — 基于 ArcGIS Maps SDK for .NET 300.0.0\n\n" +
            "实现了实习大纲 Option 2 全部 8 项内容\n" +
            "使用了现代 WPF + ArcGIS Runtime SDK 技术栈",
            "关于", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ============================================================
    //  实习4: 状态栏坐标 + 比例尺
    // ============================================================
    private void OnMapMouseMove(object sender, MouseEventArgs e)
    {
        try
        {
            var pos = e.GetPosition(mapViewMain);
            var mapPt = mapViewMain.ScreenToLocation(pos);
            if (mapPt != null)
                txtCoord.Text = $"坐标: X={mapPt.X:F1}, Y={mapPt.Y:F1}";
        }
        catch { }
    }

    private void OnViewpointChanged(object? sender, EventArgs e)
    {
        try
        {
            double scale = mapViewMain.MapScale;
            if (scale > 0 && !double.IsInfinity(scale))
                txtScale.Text = $"比例尺: 1:{scale:N0}";

            UpdateOverviewExtent();
        }
        catch { }
    }

    // ============================================================
    //  实习5: 鹰眼
    // ============================================================
    private async void UpdateOverviewExtent()
    {
        try
        {
            var vp = mapViewMain.GetCurrentViewpoint(ViewpointType.BoundingGeometry);
            if (vp?.TargetGeometry?.Extent == null) return;

            var extent = vp.TargetGeometry.Extent;
            _overviewOverlay.Graphics.Clear();

            var sym = new SimpleFillSymbol(SimpleFillSymbolStyle.Null, DrawingColor.Transparent,
                new SimpleLineSymbol(SimpleLineSymbolStyle.Solid, DrawingColor.Red, 2));
            _overviewOverlay.Graphics.Add(new Graphic(extent, sym));

            await mapViewOverview.SetViewpointAsync(new Viewpoint(extent));
        }
        catch { }
    }

    private async void OnOverviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        await NavigateOverview(e.GetPosition(mapViewOverview));
    }

    private async void OnOverviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        await NavigateOverview(e.GetPosition(mapViewOverview));
    }

    private async Task NavigateOverview(Point pt)
    {
        var mapPt = mapViewOverview.ScreenToLocation(pt);
        if (mapPt != null) await mapViewMain.SetViewpointCenterAsync(mapPt);
    }

    // ============================================================
    //  实习6: 图层树右键菜单 + 地图点击识别
    // ============================================================
    private void OnLayerRightClick(object sender, MouseButtonEventArgs e)
    {
        if (e.RightButton != MouseButtonState.Pressed) return;

        var item = treeViewLayers.SelectedItem as TreeViewItem;
        if (item?.Tag is not Layer layer) return;

        var menu = new ContextMenu();
        menu.Items.Add(CreateMenuItem("缩放到图层", async (s, ev) =>
        {
            if (layer.FullExtent != null)
                await mapViewMain.SetViewpointGeometryAsync(layer.FullExtent, 50);
        }));
        menu.Items.Add(CreateMenuItem("打开属性表", (s, ev) =>
        {
            if (layer is FeatureLayer fl) new AttributeTableWindow(fl).ShowDialog();
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("符号选择器...", (s, ev) =>
        {
            if (layer is FeatureLayer fl) new SymbologyWindow(fl).ShowDialog();
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("移除图层", (s, ev) =>
        {
            mapViewMain.Map?.OperationalLayers.Remove(layer);
            mapViewOverview.Map?.OperationalLayers.Remove(layer);
            treeViewLayers.Items.Remove(item);
        }));

        menu.IsOpen = true;
    }

    private static MenuItem CreateMenuItem(string header, RoutedEventHandler handler)
    {
        var item = new MenuItem { Header = header };
        item.Click += handler;
        return item;
    }

    private bool _identifyMode = false;
    private bool _measureMode = false;

    private async void OnMapTapped(object? sender, GeoViewInputEventArgs e)
    {
        var mapPt = e.Location;
        if (mapPt == null) return;

        if (_measureMode)
        {
            _measureMode = false;
            txtTool.Text = "工具: 漫游";
            txtStatus.Text = $"测量点: X={mapPt.X:F2}, Y={mapPt.Y:F2}";
            MessageBox.Show($"测量点:\nX={mapPt.X:F2}\nY={mapPt.Y:F2}", "测量结果");
            return;
        }

        if (_identifyMode)
        {
            _identifyMode = false;
            txtTool.Text = "工具: 漫游";
            await IdentifyFeaturesAsync(e.Position);
            return;
        }

        // 正常点击: 不做特殊处理
    }

    private async Task IdentifyFeaturesAsync(Point screenPt)
    {
        try
        {
            var layerResults = await mapViewMain.IdentifyLayersAsync(screenPt, 10, false);
            // Flatten all geo elements across layers
            var allElements = layerResults
                .SelectMany(lr => lr.GeoElements.Select(geo => new { Layer = lr.LayerContent, GeoElement = geo }))
                .ToList();

            if (allElements.Count == 0) { txtStatus.Text = "未识别到要素"; return; }

            var info = new System.Text.StringBuilder();
            int count = 0;
            foreach (var item in allElements)
            {
                if (count >= 5) break;
                if (item.Layer is not Layer layer) continue;
                info.AppendLine($"📌 图层: {layer.Name}");
                foreach (var attr in item.GeoElement.Attributes.Take(8))
                    info.AppendLine($"    {attr.Key}: {attr.Value}");
                info.AppendLine();
                count++;
            }
            MessageBox.Show(info.ToString(), "识别结果");
            txtStatus.Text = "识别完成";
        }
        catch (Exception ex) { txtStatus.Text = $"识别失败: {ex.Message}"; }
    }

    // ============================================================
    //  实习7/8 入口
    // ============================================================
    private void OpenSymbology()
    {
        var fl = GetSelectedLayer();
        if (fl != null) new SymbologyWindow(fl).ShowDialog();
    }

    private void OpenAttributeTable()
    {
        var fl = GetSelectedLayer();
        if (fl != null) new AttributeTableWindow(fl).ShowDialog();
    }

    private FeatureLayer? GetSelectedLayer()
    {
        if (treeViewLayers.SelectedItem is TreeViewItem { Tag: FeatureLayer fl })
            return fl;
        return mapViewMain.Map?.OperationalLayers.OfType<FeatureLayer>().FirstOrDefault();
    }
}
