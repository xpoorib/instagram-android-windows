using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Exceptions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.Android;

/// <summary>
/// Writes hardware settings into an AVD's config.ini. Existing keys are
/// updated in place and unknown keys are preserved; missing keys are appended.
/// </summary>
public static class AvdConfigWriter
{
    /// <summary>Builds the config.ini key/value pairs for a hardware profile.</summary>
    public static IReadOnlyDictionary<string, string> BuildUpdates(AvdHardwareProfile hardware)
    {
        if (hardware is null) throw new ArgumentNullException(nameof(hardware));

        return new Dictionary<string, string>
        {
            ["hw.ramSize"] = hardware.RamMb.ToString(),
            ["hw.cpu.ncore"] = hardware.CpuCores.ToString(),
            ["hw.lcd.width"] = hardware.ScreenWidth.ToString(),
            ["hw.lcd.height"] = hardware.ScreenHeight.ToString(),
            ["hw.lcd.density"] = hardware.ScreenDpi.ToString(),
            ["hw.gpu.mode"] = hardware.GpuMode,
            ["hw.camera.back"] = hardware.BackCamera ? "emulation" : "none",
            ["hw.camera.front"] = hardware.FrontCamera ? "emulation" : "none",
            ["hw.initialOrientation"] = "portrait",
            ["hw.mainKeys"] = "no",
            ["hw.keyboard"] = "yes",
            ["showDeviceFrame"] = "no",
            ["disk.dataPartition.size"] = FormatDataPartitionSize(hardware.DataPartitionBytes)
        };
    }

    /// <summary>Applies a hardware profile to an existing config.ini file.</summary>
    public static void ApplyToConfigFile(string configPath, AvdHardwareProfile hardware)
    {
        if (string.IsNullOrWhiteSpace(configPath)) throw new ArgumentException("Config path is required.", nameof(configPath));
        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException("AVD config.ini not found.", configPath);
        }

        IReadOnlyDictionary<string, string> updates = BuildUpdates(hardware);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<string>();

        foreach (string line in File.ReadAllLines(configPath))
        {
            int separator = line.IndexOf('=');
            if (separator > 0)
            {
                string key = line.Substring(0, separator).Trim();
                if (updates.TryGetValue(key, out string? value))
                {
                    lines.Add(key + "=" + value);
                    seen.Add(key);
                    continue;
                }
            }

            lines.Add(line);
        }

        foreach (KeyValuePair<string, string> pair in updates)
        {
            if (!seen.Contains(pair.Key))
            {
                lines.Add(pair.Key + "=" + pair.Value);
            }
        }

        File.WriteAllLines(configPath, lines);
    }

    private static string FormatDataPartitionSize(long bytes)
    {
        const long gigabyte = 1024L * 1024 * 1024;
        if (bytes % gigabyte == 0)
        {
            return (bytes / gigabyte) + "G";
        }

        return (bytes / (1024L * 1024)) + "M";
    }
}

/// <summary>
/// Creates, lists, configures and deletes Android Virtual Devices using
/// avdmanager. AVDs live in an application-local ANDROID_AVD_HOME so the
/// whole runtime can be removed cleanly.
/// </summary>
public sealed class AvdManager : IAvdManager
{
    private readonly AppSettings _settings;
    private readonly IProcessRunner _processRunner;
    private readonly IAppLogger _logger;

    public AvdManager(AppSettings settings, IProcessRunner processRunner, IAppLogger logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string AvdHome => RuntimePaths.AvdHome;

    public async Task CreateAsync(string name, string systemImage, string deviceProfile, AvdHardwareProfile hardware, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("AVD name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(systemImage)) throw new ArgumentException("System image is required.", nameof(systemImage));
        if (string.IsNullOrWhiteSpace(deviceProfile)) throw new ArgumentException("Device profile is required.", nameof(deviceProfile));
        if (hardware is null) throw new ArgumentNullException(nameof(hardware));

        if (!File.Exists(SdkLocator.GetAvdManagerPath(_settings.SdkRoot)))
        {
            throw new SdkNotFoundException("avdmanager is not available. Install the Android command-line tools first.");
        }

        Directory.CreateDirectory(AvdHome);

        var arguments = new List<string>
        {
            "/c",
            SdkLocator.GetAvdManagerPath(_settings.SdkRoot),
            "create", "avd",
            "-n", name,
            "-k", systemImage,
            "-d", deviceProfile,
            "--force"
        };

        progress?.Report($"Creating Android virtual device '{name}'...");
        ProcessResult result = await _processRunner.RunStreamingAsync(
            "cmd.exe",
            arguments,
            line => progress?.Report(line),
            new ProcessRunOptions
            {
                Timeout = TimeSpan.FromMinutes(10),
                // Decline the optional custom hardware profile prompt; we write config.ini ourselves.
                StandardInput = "no\n",
                EnvironmentVariables = BuildEnvironment()
            },
            cancellationToken);

        if (result.TimedOut || !result.Succeeded)
        {
            throw new SdkInstallException(
                $"avdmanager failed to create AVD '{name}' (exit code {result.ExitCode}). Output: {Truncate(result.StandardOutput + result.StandardError)}");
        }

        AvdInfo? created = Get(name);
        if (created is null)
        {
            throw new SdkInstallException($"avdmanager reported success but AVD '{name}' was not found.");
        }

        ApplyHardwareProfile(name, hardware);
        _logger.Information(nameof(AvdManager), $"Created AVD '{name}' with system image '{systemImage}'.");
    }

    public IReadOnlyList<AvdInfo> List()
    {
        var result = new List<AvdInfo>();
        if (!Directory.Exists(AvdHome))
        {
            return result;
        }

        foreach (string iniFile in Directory.EnumerateFiles(AvdHome, "*.ini"))
        {
            string name = Path.GetFileNameWithoutExtension(iniFile);
            AvdInfo? info = ReadAvd(iniFile, name);
            if (info is not null)
            {
                result.Add(info);
            }
        }

        return result.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public AvdInfo? Get(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string iniFile = Path.Combine(AvdHome, name + ".ini");
        return File.Exists(iniFile) ? ReadAvd(iniFile, name) : null;
    }

    public void ApplyHardwareProfile(string name, AvdHardwareProfile hardware)
    {
        AvdInfo? info = Get(name);
        if (info is null)
        {
            throw new SdkNotFoundException($"AVD '{name}' does not exist.");
        }

        AvdConfigWriter.ApplyToConfigFile(info.ConfigPath, hardware);
        _logger.Information(nameof(AvdManager), $"Applied hardware profile to AVD '{name}'.");
    }

    public void Delete(string name)
    {
        AvdInfo? info = Get(name);
        if (info is null)
        {
            throw new SdkNotFoundException($"AVD '{name}' does not exist.");
        }

        if (Directory.Exists(info.Path))
        {
            Directory.Delete(info.Path, recursive: true);
        }

        string iniFile = Path.Combine(AvdHome, name + ".ini");
        if (File.Exists(iniFile))
        {
            File.Delete(iniFile);
        }

        _logger.Warning(nameof(AvdManager), $"Deleted AVD '{name}'.");
    }

    private AvdInfo? ReadAvd(string iniFile, string name)
    {
        string? avdPath = ReadIniValue(iniFile, "path");
        if (string.IsNullOrWhiteSpace(avdPath))
        {
            return null;
        }

        string configPath = Path.Combine(avdPath, "config.ini");
        var info = new AvdInfo
        {
            Name = name,
            Path = avdPath,
            ConfigPath = configPath,
            IsValid = false
        };

        if (!File.Exists(configPath))
        {
            info.ValidationProblem = "config.ini is missing";
            return info;
        }

        string? sysdir = ReadIniValue(configPath, "image.sysdir.1");
        if (!string.IsNullOrWhiteSpace(sysdir))
        {
            // sysdir looks like "system-images\android-34\google_apis_playstore\x86_64\"
            string relative = sysdir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            info.SystemImage = relative.Replace(Path.DirectorySeparatorChar, ';').Replace(Path.AltDirectorySeparatorChar, ';');
            info.ApiLevel = ParseApiLevel(relative);
        }

        info.TargetDevice = ReadIniValue(configPath, "hw.device.name");

        string systemImageDir = string.IsNullOrWhiteSpace(sysdir)
            ? string.Empty
            : Path.Combine(_settings.SdkRoot, sysdir);
        bool systemImagePresent = !string.IsNullOrWhiteSpace(sysdir) && Directory.Exists(systemImageDir);

        if (systemImagePresent)
        {
            info.IsValid = true;
        }
        else
        {
            info.ValidationProblem = string.IsNullOrWhiteSpace(sysdir)
                ? "system image is not recorded in config.ini"
                : $"system image directory is missing: {systemImageDir}";
        }

        return info;
    }

    private static string? ReadIniValue(string filePath, string key)
    {
        try
        {
            foreach (string line in File.ReadLines(filePath))
            {
                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                string currentKey = line.Substring(0, separator).Trim();
                if (string.Equals(currentKey, key, StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(separator + 1).Trim();
                }
            }
        }
        catch (IOException)
        {
            return null;
        }

        return null;
    }

    private static int ParseApiLevel(string sysdir)
    {
        foreach (string segment in sysdir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment.StartsWith("android-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(segment.Substring("android-".Length), out int level))
            {
                return level;
            }
        }

        return 0;
    }

    private Dictionary<string, string> BuildEnvironment()
    {
        return new Dictionary<string, string>
        {
            ["ANDROID_AVD_HOME"] = AvdHome,
            ["ANDROID_SDK_ROOT"] = _settings.SdkRoot,
            ["ANDROID_HOME"] = _settings.SdkRoot
        };
    }

    private static string Truncate(string text)
    {
        const int max = 2000;
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return text.Length <= max ? text : text.Substring(0, max) + "...";
    }
}
