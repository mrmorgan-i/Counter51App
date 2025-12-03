using System.Text.Json;
using Counter51.Core.Interfaces;
using Counter51.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Counter51.Infrastructure.Data;

/// <summary>
/// Service for managing application settings
/// </summary>
public class SettingsService : ISettingsService
{
    private readonly Counter51DbContext _db;

    public SettingsService(Counter51DbContext db)
    {
        _db = db;
    }

    public async Task<AppSettings> LoadAsync(CancellationToken ct = default)
    {
        var json = await GetAsync("app_settings", ct);
        if (string.IsNullOrEmpty(json))
        {
            return new AppSettings();
        }

        return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(settings);
        await SetAsync("app_settings", json, ct);
    }

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        var setting = await _db.Settings.FindAsync([key], ct);
        return setting?.Value;
    }

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        var setting = await _db.Settings.FindAsync([key], ct);
        if (setting is null)
        {
            _db.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }

        await _db.SaveChangesAsync(ct);
    }
}

