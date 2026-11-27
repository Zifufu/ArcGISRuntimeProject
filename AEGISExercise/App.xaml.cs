using System.Windows;
using Esri.ArcGISRuntime;

namespace AEGISExercise;

public partial class App : Application
{
    private void Application_Startup(object sender, StartupEventArgs e)
    {
        try
        {
            // 初始化 ArcGIS Runtime (必须最先调用)
            // 若需在线底图，在这里设置: ArcGISRuntimeEnvironment.ApiKey = "YOUR_KEY";
            ArcGISRuntimeEnvironment.Initialize();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"ArcGIS Runtime 初始化失败:\n\n{ex.Message}\n\n" +
                "请确认 Esri.ArcGISRuntime.WPF NuGet 包已正确安装。",
                "启动错误", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        var mainWindow = new MainWindow();
        mainWindow.Show();
    }
}
