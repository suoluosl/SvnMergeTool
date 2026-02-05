using Microsoft.Extensions.DependencyInjection;
using SvnBatchTool.Core.Interfaces;
using SvnBatchTool.Core.Services;
using SvnBatchTool.UI.ViewModels;
using System.Windows;
using System.IO;
using System.Windows.Threading;
using System.Diagnostics;
using MessageBox = System.Windows.MessageBox;

namespace SvnBatchTool.UI;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;
    private readonly string _logDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SvnMergeTool"
    );
    private readonly string _logPath;

    public App()
    {
        // 初始化日志路径C:\Users\Administrator\AppData\Local\SvnMergeTool\error.log
        _logPath = Path.Combine(_logDir, "error.log");

        // 确保日志目录存在
        try
        {
            if (!Directory.Exists(_logDir))
            {
                Directory.CreateDirectory(_logDir);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"创建日志目录失败：{ex.Message}", "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // 添加全局异常处理
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISvnService, SvnService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            // 检查 SVN 命令行是否可用
            var svnPath = "svn.exe";
            if (!IsCommandAvailable(svnPath))
            {
                MessageBox.Show("未能找到 SVN 命令行工具。请确保已安装 TortoiseSVN 并将其命令行工具添加到系统路径中。\n\n" +
                              "安装 TortoiseSVN 时，请勾选「Command line client tools」选项。",
                              "错误",
                              MessageBoxButton.OK,
                              MessageBoxImage.Error);
                ShowErrorLog();
                Shutdown();
                return;
            }

            base.OnStartup(e);

            var mainWindow = _serviceProvider?.GetService<MainWindow>();
            mainWindow?.Show();
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show($"程序启动时发生错误：{ex.Message}",
                          "错误",
                          MessageBoxButton.OK,
                          MessageBoxImage.Error);
            ShowErrorLog();
            Shutdown();
        }
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);
        MessageBox.Show($"程序发生错误：{e.Exception.Message}",
                      "错误",
                      MessageBoxButton.OK,
                      MessageBoxImage.Error);
        ShowErrorLog();
        e.Handled = true;
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LogError(ex);
            MessageBox.Show($"程序发生严重错误：{ex.Message}",
                          "错误",
                          MessageBoxButton.OK,
                          MessageBoxImage.Error);
            ShowErrorLog();
        }
    }

    private void LogError(Exception ex)
    {
        try
        {
            var logMessage = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\n" +
                           $"Message: {ex.Message}\n" +
                           $"Source: {ex.Source}\n" +
                           $"StackTrace: {ex.StackTrace}\n" +
                           $"TargetSite: {ex.TargetSite}\n" +
                           new string('-', 80) + "\n";

            File.AppendAllText(_logPath, logMessage);
        }
        catch
        {
            // 如果连日志都无法写入，我们也无能为力了
        }
    }

    private void ShowErrorLog()
    {
        if (File.Exists(_logPath))
        {
            var result = MessageBox.Show(
                $"是否要查看错误日志？\n\n日志文件位置：{_logPath}",
                "查看日志",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"/select,\"{_logPath}\"",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // 如果无法打开文件资源管理器，至少显示路径
                    MessageBox.Show($"无法自动打开日志文件，请手动查看：\n{_logPath}",
                                  "提示",
                                  MessageBoxButton.OK,
                                  MessageBoxImage.Information);
                }
            }
        }
    }

    private bool IsCommandAvailable(string command)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = "--version",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.WaitForExit(3000); // 等待最多3秒
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}

