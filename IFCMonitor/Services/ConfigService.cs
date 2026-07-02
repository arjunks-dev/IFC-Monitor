using System.IO;
using IFCMonitor.Models;
using Newtonsoft.Json;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Loads config.json from the application directory and watches for changes.
/// </summary>
public sealed class ConfigService : IConfigService, IDisposable
{
    private readonly ILogger _logger;
    private readonly object _sync = new();
    private FileSystemWatcher? _watcher;
    private AppSettings _current = new();
    private bool _disposed;

    public ConfigService()
    {
        _logger = Log.ForContext<ConfigService>();
        ConfigFilePath = Path.Combine(AppContext.BaseDirectory, "config.json");
    }

    public AppSettings Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    public string ConfigFilePath { get; }

    public event EventHandler<AppSettings>? ConfigurationChanged;

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(ConfigFilePath))
        {
            var defaultSettings = CreateDefaultSettings();
            await SaveAsync(defaultSettings, cancellationToken).ConfigureAwait(false);
            ApplySettings(defaultSettings);
            EnsureWatcher();
            return defaultSettings;
        }

        await using var stream = new FileStream(
            ConfigFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);

        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        var settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
        Validate(settings);
        ApplySettings(settings);
        EnsureWatcher();
        return settings;
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(settings);

        var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
        await File.WriteAllTextAsync(ConfigFilePath, json, cancellationToken).ConfigureAwait(false);
        ApplySettings(settings);
        ConfigurationChanged?.Invoke(this, Current);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _watcher?.Dispose();
    }

    private void EnsureWatcher()
    {
        if (_watcher is not null)
        {
            return;
        }

        var directory = Path.GetDirectoryName(ConfigFilePath)!;
        var fileName = Path.GetFileName(ConfigFilePath);

        _watcher = new FileSystemWatcher(directory, fileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
        };

        _watcher.Changed += OnConfigFileChanged;
        _watcher.Created += OnConfigFileChanged;
        _watcher.Renamed += OnConfigFileChanged;
        _watcher.EnableRaisingEvents = true;
    }

    private async void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        try
        {
            await Task.Delay(250).ConfigureAwait(false);
            await LoadAsync().ConfigureAwait(false);
            _logger.Information("Configuration reloaded from {Path}", ConfigFilePath);
            ConfigurationChanged?.Invoke(this, Current);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to reload configuration from {Path}", ConfigFilePath);
        }
    }

    private void ApplySettings(AppSettings settings)
    {
        lock (_sync)
        {
            _current = settings;
        }
    }

    private static void Validate(AppSettings settings)
    {
        if (settings.ScanIntervalMinutes < 1)
        {
            throw new InvalidOperationException("ScanIntervalMinutes must be at least 1.");
        }

        if (settings.ConnectionCheckIntervalSeconds < 1)
        {
            throw new InvalidOperationException("ConnectionCheckIntervalSeconds must be at least 1.");
        }

        if (settings.ConnectionWaitSeconds < settings.ConnectionCheckIntervalSeconds)
        {
            throw new InvalidOperationException("ConnectionWaitSeconds must be greater than or equal to ConnectionCheckIntervalSeconds.");
        }

        if (settings.RetryCount < 0)
        {
            throw new InvalidOperationException("RetryCount must be 0 or greater.");
        }

        if (settings.DialogMonitorTimeoutSeconds < 1)
        {
            throw new InvalidOperationException("DialogMonitorTimeoutSeconds must be at least 1.");
        }

        foreach (var property in settings.Properties)
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                throw new InvalidOperationException("Each property must have a Name.");
            }

            if (string.IsNullOrWhiteSpace(property.Ip))
            {
                throw new InvalidOperationException($"Property '{property.Name}' must have an Ip.");
            }

            if (property.Port <= 0 || property.Port > 65535)
            {
                throw new InvalidOperationException($"Property '{property.Name}' has an invalid Port.");
            }

            if (property.ExpectedConnections < 1)
            {
                throw new InvalidOperationException($"Property '{property.Name}' must have ExpectedConnections >= 1.");
            }
        }
    }

    private static AppSettings CreateDefaultSettings()
    {
        return new AppSettings
        {
            Properties =
            [
                new PropertyConfig
                {
                    Name = "Example Property",
                    Ip = "127.0.0.1",
                    Port = 5001,
                    ExpectedConnections = 1,
                    ExecutablePath = @"C:\Path\To\Ifc8.exe",
                    XmlConfigPath = @"C:\Path\To\Ifc8Config_XML.xml"
                }
            ]
        };
    }
}
