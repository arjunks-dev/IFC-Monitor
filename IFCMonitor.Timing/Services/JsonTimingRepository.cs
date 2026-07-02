using System.Text;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;
using Newtonsoft.Json;

namespace IFCMonitor.Timing.Services;

/// <summary>
/// JSON file persistence for <see cref="TimingProfilesDocument"/>.
/// </summary>
public sealed class JsonTimingRepository : ITimingRepository
{
    private readonly string _filePath;
    private readonly object _sync = new();

    public JsonTimingRepository(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(AppContext.BaseDirectory, "TimingProfiles.json");
    }

    public string FilePath => _filePath;

    public async Task<TimingProfilesDocument> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(_filePath))
        {
            return new TimingProfilesDocument();
        }

        await using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        return JsonConvert.DeserializeObject<TimingProfilesDocument>(json) ?? new TimingProfilesDocument();
    }

    public async Task SaveAsync(TimingProfilesDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var json = JsonConvert.SerializeObject(document, Formatting.Indented);

        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        }

        await File.WriteAllTextAsync(_filePath, json, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
    }
}
