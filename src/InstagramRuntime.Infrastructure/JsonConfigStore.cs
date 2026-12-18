using System;
using System.IO;
using System.Text.Json;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Enums;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Infrastructure;

/// <summary>
/// Persists <see cref="AppSettings"/> as indented JSON with atomic writes.
/// A corrupt settings file is quarantined (never silently deleted) and
/// replaced with defaults so the application can always start.
/// </summary>
public sealed class JsonConfigStore : IConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = null
    };

    private readonly IAppLogger _logger;
    private readonly object _gate = new();

    public string SettingsPath { get; }

    public JsonConfigStore(string settingsPath, IAppLogger logger)
    {
        SettingsPath = settingsPath ?? throw new ArgumentNullException(nameof(settingsPath));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            try
            {
                string json = File.ReadAllText(SettingsPath);
                AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings is null)
                {
                    throw new ConfigurationException("Settings file deserialized to null.");
                }

                return settings;
            }
            catch (Exception ex) when (ex is JsonException or ConfigurationException or IOException)
            {
                // Quarantine the corrupt file for later inspection instead of deleting user data.
                string quarantinePath = SettingsPath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try
                {
                    File.Copy(SettingsPath, quarantinePath, overwrite: false);
                }
                catch (Exception copyEx)
                {
                    _logger.Error(nameof(JsonConfigStore), "Failed to quarantine corrupt settings file.", copyEx);
                }

                _logger.Error(nameof(JsonConfigStore),
                    $"Settings file is corrupt and was quarantined to '{quarantinePath}'. Defaults will be used.",
                    ex);
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        if (settings is null) throw new ArgumentNullException(nameof(settings));

        lock (_gate)
        {
            string? directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = SettingsPath + ".tmp";
            try
            {
                string json = JsonSerializer.Serialize(settings, JsonOptions);
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, SettingsPath, overwrite: true);
            }
            catch (Exception ex)
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Best effort cleanup only.
                }

                throw new ConfigurationException($"Failed to save settings to '{SettingsPath}'.", ex);
            }

            _logger.Debug(nameof(JsonConfigStore), $"Settings saved to '{SettingsPath}'.");
        }
    }
}
