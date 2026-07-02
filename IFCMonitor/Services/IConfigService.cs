using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Loads and watches application configuration for hot reload.
/// </summary>
public interface IConfigService
{
    AppSettings Current { get; }

    string ConfigFilePath { get; }

    event EventHandler<AppSettings>? ConfigurationChanged;

    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
