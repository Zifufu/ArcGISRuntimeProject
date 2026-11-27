using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Esri.ArcGISRuntime.Geometry;
using Esri.ArcGISRuntime.Mapping;
using Esri.ArcGISRuntime.Symbology;
using Esri.ArcGISRuntime.UI;
using DrawingColor = System.Drawing.Color;

namespace AEGISExercise;

/// <summary>
/// 实习7: 符号选择器 (WPF)
/// </summary>
public partial class SymbologyWindow : Window
{
    private readonly FeatureLayer _layer;
    private readonly GeometryType _geomType;
    private DrawingColor _mainColor = DrawingColor.CornflowerBlue;

    public SymbologyWindow(FeatureLayer layer)
    {
        InitializeComponent();
        _layer = layer;
        _geomType = layer.FeatureTable?.GeometryType ?? GeometryType.Polygon;
        Title = $"符号选择器 — {layer.Name}";

        // 从当前渲染器读取颜色
        if (layer.Renderer is SimpleRenderer sr && sr.Symbol != null)
        {
            if (sr.Symbol is SimpleFillSymbol f)
            {
                _mainColor = f.Color == default ? DrawingColor.CornflowerBlue : f.Color;
                sldWidth.Value = (f.Outline as SimpleLineSymbol)?.Width ?? 1.5;
            }
            else if (sr.Symbol is SimpleLineSymbol l)
            {
                _mainColor = l.Color == default ? DrawingColor.Red : l.Color;
                sldWidth.Value = l.Width;
            }
            else if (sr.Symbol is SimpleMarkerSymbol m)
            {
                _mainColor = m.Color == default ? DrawingColor.Red : m.Color;
                sldSize.Value = m.Size;
            }
        }

        SetupUI();
        rectColor.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(_mainColor.A, _mainColor.R, _mainColor.G, _mainColor.B));
        DrawPreview();
    }

    private void SetupUI()
    {
        // 根据几何类型显示/隐藏控件
        if (_geomType == GeometryType.Polygon)
        {
            cmbType.ItemsSource = new[] { "实体填充", "斜线填充", "透明+边框" };
            cmbType.SelectedIndex = 0;
            pnlWidth.Visibility = Visibility.Visible;
            pnlSize.Visibility = Visibility.Collapsed;
            pnlFill.Visibility = Visibility.Visible;
            cmbFill.SelectedIndex = 0;
        }
        else if (_geomType == GeometryType.Polyline)
        {
            cmbType.ItemsSource = new[] { "实线", "虚线", "点线", "点划线" };
            cmbType.SelectedIndex = 0;
            pnlWidth.Visibility = Visibility.Visible;
            pnlSize.Visibility = Visibility.Collapsed;
            pnlFill.Visibility = Visibility.Collapsed;
        }
        else
        {
            cmbType.ItemsSource = new[] { "圆形", "方形", "三角形", "菱形", "十字" };
            cmbType.SelectedIndex = 0;
            pnlWidth.Visibility = Visibility.Collapsed;
            pnlSize.Visibility = Visibility.Visible;
            pnlFill.Visibility = Visibility.Collapsed;
        }
    }

    private void OnParamChanged(object sender, RoutedEventArgs e) => DrawPreview();
    private void OnParamChanged(object sender, SelectionChangedEventArgs e) => DrawPreview();

    private static readonly DrawingColor[] _presetColors = new[]
    {
        DrawingColor.Red, DrawingColor.Blue, DrawingColor.Green, DrawingColor.Yellow,
        DrawingColor.Orange, DrawingColor.Purple, DrawingColor.Gray, DrawingColor.Black,
        DrawingColor.White, DrawingColor.CornflowerBlue
    };
    private int _colorIndex = 0;

    private void OnPickColor(object sender, RoutedEventArgs e)
    {
        _colorIndex = (_colorIndex + 1) % _presetColors.Length;
        _mainColor = _presetColors[_colorIndex];
        if (rectColor != null)
            rectColor.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(
                _mainColor.A, _mainColor.R, _mainColor.G, _mainColor.B));
        DrawPreview();
    }

    private void DrawPreview()
    {
        if (canvasPreview == null) return;

        if (lblWidth != null && sldWidth != null)
            lblWidth.Content = sldWidth.Value.ToString("F1");
        if (lblSize != null && sldSize != null)
            lblSize.Content = sldSize.Value.ToString("F0");

        canvasPreview.Children.Clear();
        double cx = 190, cy = 34;

        switch (_geomType)
        {
            case GeometryType.Polygon:
                int fillIdx = cmbFill?.SelectedIndex ?? 0;
                byte alpha = fillIdx == 1 ? (byte)128 : (byte)180;
                double lineW = sldWidth?.Value ?? 1.5;
                var rect = new Rectangle
                {
                    Width = 80, Height = 40,
                    Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, _mainColor.R, _mainColor.G, _mainColor.B)),
                    Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(_mainColor.A, _mainColor.R, _mainColor.G, _mainColor.B)),
                    StrokeThickness = lineW
                };
                Canvas.SetLeft(rect, cx - 40); Canvas.SetTop(rect, cy - 20);
                canvasPreview.Children.Add(rect);
                break;

            case GeometryType.Polyline:
                var line = new Line
                {
                    X1 = cx - 50, Y1 = cy, X2 = cx + 50, Y2 = cy,
                    Stroke = new SolidColorBrush(System.Windows.Media.Color.FromArgb(_mainColor.A, _mainColor.R, _mainColor.G, _mainColor.B)),
                    StrokeThickness = sldWidth?.Value ?? 1.5
                };
                canvasPreview.Children.Add(line);
                break;

            case GeometryType.Point:
                double sz = sldSize?.Value ?? 10;
                var dot = new Ellipse
                {
                    Width = sz, Height = sz,
                    Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(_mainColor.A, _mainColor.R, _mainColor.G, _mainColor.B))
                };
                Canvas.SetLeft(dot, cx - sz / 2); Canvas.SetTop(dot, cy - sz / 2);
                canvasPreview.Children.Add(dot);
                break;
        }
    }

    private Symbol BuildSymbol()
    {
        double width = sldWidth?.Value ?? 1.5;
        double size = sldSize?.Value ?? 10;

        return _geomType switch
        {
            GeometryType.Polygon =>
                new SimpleFillSymbol(
                    (cmbFill?.SelectedIndex == 2) ? SimpleFillSymbolStyle.Null : SimpleFillSymbolStyle.Solid,
                    (cmbFill?.SelectedIndex == 1)
                        ? DrawingColor.FromArgb(128, _mainColor.R, _mainColor.G, _mainColor.B)
                        : _mainColor,
                    new SimpleLineSymbol(SimpleLineSymbolStyle.Solid, _mainColor, width)),

            GeometryType.Polyline =>
                new SimpleLineSymbol(
                    cmbType?.SelectedIndex switch { 0 => SimpleLineSymbolStyle.Solid, 1 => SimpleLineSymbolStyle.Dash,
                        2 => SimpleLineSymbolStyle.Dot, 3 => SimpleLineSymbolStyle.DashDot, _ => SimpleLineSymbolStyle.Solid },
                    _mainColor, width),

            GeometryType.Point =>
                new SimpleMarkerSymbol(
                    cmbType?.SelectedIndex switch { 0 => SimpleMarkerSymbolStyle.Circle, 1 => SimpleMarkerSymbolStyle.Square,
                        2 => SimpleMarkerSymbolStyle.Triangle, 3 => SimpleMarkerSymbolStyle.Diamond, 4 => SimpleMarkerSymbolStyle.Cross,
                        _ => SimpleMarkerSymbolStyle.Circle },
                    _mainColor, size),

            _ => new SimpleMarkerSymbol(SimpleMarkerSymbolStyle.Circle, _mainColor, 10)
        };
    }

    private void OnApply(object sender, RoutedEventArgs e)
    {
        _layer.Renderer = new SimpleRenderer(BuildSymbol());
    }

    private void OnOK(object sender, RoutedEventArgs e)
    {
        _layer.Renderer = new SimpleRenderer(BuildSymbol());
        DialogResult = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}