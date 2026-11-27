using System.Data;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Esri.ArcGISRuntime.Data;
using Esri.ArcGISRuntime.Mapping;

namespace AEGISExercise;

/// <summary>
/// 实习8: 属性表查询显示 (WPF)
/// </summary>
public partial class AttributeTableWindow : Window
{
    private readonly FeatureLayer _layer;
    private readonly List<Feature> _features = [];
    private DataTable? _dataTable;

    public AttributeTableWindow(FeatureLayer layer)
    {
        InitializeComponent();
        _layer = layer;
        Title = $"属性表 — {layer.Name}";
        _ = LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        try
        {
            txtStatus.Text = "正在加载...";
            Mouse.OverrideCursor = Cursors.Wait;

            var table = _layer.FeatureTable;
            if (table == null) { txtStatus.Text = "要素表为空"; return; }

            // 构建 DataTable
            _dataTable = new DataTable();
            var fieldNames = new List<string>();

            foreach (var field in table.Fields.Where(f =>
                f.FieldType != FieldType.Geometry && f.FieldType != FieldType.Blob))
            {
                var colName = field.Name;
                fieldNames.Add(colName);
                _dataTable.Columns.Add(colName, typeof(string));
            }

            // 查询要素
            var qp = new QueryParameters { WhereClause = "1=1" };
            var result = await table.QueryFeaturesAsync(qp);

            _features.Clear();
            foreach (var feat in result)
            {
                _features.Add(feat);
                var row = _dataTable.NewRow();
                foreach (var fn in fieldNames)
                {
                    feat.Attributes.TryGetValue(fn, out var val);
                    row[fn] = val?.ToString() ?? "<null>";
                }
                _dataTable.Rows.Add(row);
            }

            dgv.ItemsSource = _dataTable.DefaultView;
            lblCount.Content = $"要素: {_features.Count}";
            txtStatus.Text = $"加载完成 — {_features.Count} 条记录, {fieldNames.Count} 个字段";
        }
        catch (Exception ex) { txtStatus.Text = $"加载失败: {ex.Message}"; }
        finally { Mouse.OverrideCursor = null; }
    }

    private async void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dgv.SelectedItem is not DataRowView drv) return;
        int idx = _dataTable!.Rows.IndexOf(drv.Row);
        if (idx < 0 || idx >= _features.Count) return;

        var feat = _features[idx];
        if (feat.Geometry?.Extent == null) return;

        try
        {
            // 查找主窗口的 MapView 并缩放
            if (Application.Current.Windows.OfType<MainWindow>().FirstOrDefault() is MainWindow mainWin)
            {
                var mapView = mainWin.FindName("mapViewMain") as Esri.ArcGISRuntime.UI.Controls.MapView;
                if (mapView != null)
                    await mapView.SetViewpointGeometryAsync(feat.Geometry.Extent, 30);
            }
        }
        catch (Exception ex) { txtStatus.Text = $"缩放失败: {ex.Message}"; }
    }

    private async void OnRefresh(object sender, RoutedEventArgs e) => await LoadDataAsync();

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) DoSearch();
    }

    private void OnSearch(object sender, RoutedEventArgs e) => DoSearch();

    private void DoSearch()
    {
        if (string.IsNullOrWhiteSpace(txtSearch.Text)) { dgv.SelectedIndex = -1; return; }
        var search = txtSearch.Text.ToLower();

        foreach (var item in dgv.Items)
        {
            if (item is DataRowView drv)
            {
                foreach (var col in drv.Row.ItemArray)
                {
                    if (col?.ToString()?.ToLower().Contains(search) == true)
                    {
                        dgv.SelectedItem = item;
                        dgv.ScrollIntoView(item);
                        txtStatus.Text = "找到匹配记录";
                        return;
                    }
                }
            }
        }
        txtStatus.Text = "未找到匹配";
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        if (_dataTable == null) return;

        var dlg = new Microsoft.Win32.SaveFileDialog { Title = "导出属性表", Filter = "CSV (*.csv)|*.csv" };
        if (dlg.ShowDialog() != true) return;

        try
        {
            using var sw = new StreamWriter(dlg.FileName, false, Encoding.UTF8);
            // Header
            sw.WriteLine(string.Join(",", _dataTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName)));
            // Rows
            foreach (DataRow row in _dataTable.Rows)
            {
                var vals = row.ItemArray.Select(v =>
                {
                    var s = v?.ToString() ?? "";
                    return s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
                });
                sw.WriteLine(string.Join(",", vals));
            }
            txtStatus.Text = $"已导出: {dlg.FileName}";
            MessageBox.Show("导出成功!", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { txtStatus.Text = $"导出失败: {ex.Message}"; }
    }
}
