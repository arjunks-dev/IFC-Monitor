using System.IO;
using System.Windows;
using IFCMonitor.Helpers;
using IFCMonitor.Services;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Services;
using IFCMonitor.Timing.Statistics;
using IFCMonitor.ViewModels;
using IFCMonitor.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace IFCMonitor;

/// <summary>
/// Application entry point with dependency injection, logging, and single-instance enforcement.
/// </summary>
public partial class App : System.Windows.Application
{
    private IHost? _host;
    private SingleInstanceGuard? _singleInstanceGuard;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!SingleInstanceGuard.TryAcquire(out _singleInstanceGuard))
        {
            MessageBox.Show(
                "IFC Monitor is already running.",
                "IFC Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var logsDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
        Directory.CreateDirectory(logsDirectory);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logsDirectory, "application-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        try
        {
            _host = Host.CreateDefaultBuilder()
                .UseSerilog()
                .ConfigureServices(ConfigureServices)
                .Build();

            await _host.StartAsync().ConfigureAwait(true);

            var configService = _host.Services.GetRequiredService<IConfigService>();
            var settings = await configService.LoadAsync().ConfigureAwait(true);

            var timingEngine = _host.Services.GetRequiredService<ITimingEngine>();
            await timingEngine.InitializeAsync(settings.Properties.Select(p => p.Name)).ConfigureAwait(true);

            configService.ConfigurationChanged += async (_, updated) =>
            {
                await timingEngine.InitializeAsync(updated.Properties.Select(p => p.Name)).ConfigureAwait(true);
            };

            var monitorService = _host.Services.GetRequiredService<IMonitorService>();
            await monitorService.StartAsync().ConfigureAwait(true);

            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application failed to start");
            MessageBox.Show(
                $"IFC Monitor failed to start:\n{ex.Message}",
                "IFC Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_host is not null)
            {
                var monitorService = _host.Services.GetService<IMonitorService>();
                if (monitorService is not null)
                {
                    await monitorService.StopAsync().ConfigureAwait(true);
                }

                await _host.StopAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                _host.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error during application shutdown");
        }
        finally
        {
            _singleInstanceGuard?.Dispose();
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IConfigService, ConfigService>();
        services.AddSingleton<IProcessService, ProcessService>();
        services.AddSingleton<INetworkService, NetworkService>();
        services.AddSingleton<ILoggingService, LoggingService>();
        services.AddSingleton<IDialogAutomationService, DialogAutomationService>();
        services.AddSingleton<IApplicationReadyService, ApplicationReadyService>();
        services.AddSingleton<IUiHealthService, UiHealthService>();
        services.AddSingleton<IProtocolHealthService, ProtocolHealthService>();
        services.AddSingleton<IUiLockService, UiLockService>();
        services.AddSingleton<ITimingRepository, JsonTimingRepository>();
        services.AddSingleton<ITimingPredictor, PredictionCalculator>();
        services.AddSingleton<ITimingEngine, TimingEngine>();
        services.AddSingleton<IRestartCoordinator, RestartCoordinator>();
        services.AddSingleton<IMonitorService, MonitorService>();

        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
