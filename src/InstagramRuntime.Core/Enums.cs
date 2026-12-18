namespace InstagramRuntime.Core.Enums;

/// <summary>Severity of a structured log entry.</summary>
public enum LogLevel
{
    Trace = 0,
    Debug = 1,
    Information = 2,
    Warning = 3,
    Error = 4,
    Critical = 5
}

/// <summary>Performance profile used to size the Android virtual device.</summary>
public enum PerformanceProfile
{
    /// <summary>Minimal RAM/CPU allocation for low-end machines.</summary>
    LowResource = 0,

    /// <summary>Balanced allocation for typical mid-range machines.</summary>
    Balanced = 1,

    /// <summary>Generous allocation for powerful machines.</summary>
    HighPerformance = 2
}

/// <summary>Lifecycle state of the Android emulator process.</summary>
public enum EmulatorState
{
    Unknown = 0,
    Stopped = 1,
    Starting = 2,
    Booting = 3,
    Running = 4,
    Stopping = 5,
    Error = 6
}

/// <summary>Steps of the first-run setup wizard, in execution order.</summary>
public enum SetupStep
{
    Welcome = 0,
    SystemCheck = 1,
    Virtualization = 2,
    SdkComponents = 3,
    Licenses = 4,
    SystemImage = 5,
    CreateDevice = 6,
    BootTest = 7,
    InstallInstagram = 8,
    Complete = 9
}

/// <summary>Result of checking whether Instagram can be installed on the device.</summary>
public enum InstagramInstallStatus
{
    /// <summary>Instagram is not installed and Google Play is not available.</summary>
    PlayStoreMissing = 0,

    /// <summary>Google Play is available; Instagram can be installed from the Play Store.</summary>
    PlayStoreAvailable = 1,

    /// <summary>Instagram is already installed.</summary>
    Installed = 2
}

/// <summary>Outcome of a single diagnostics health check.</summary>
public enum HealthStatus
{
    Passed = 0,
    Warning = 1,
    Failed = 2
}
