using System;

namespace InstagramRuntime.Core.Exceptions;

/// <summary>Base exception for all Instagram Runtime failures.</summary>
public class RuntimeException : Exception
{
    public RuntimeException(string message) : base(message) { }
    public RuntimeException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when the Android SDK cannot be located or is incomplete.</summary>
public sealed class SdkNotFoundException : RuntimeException
{
    public SdkNotFoundException(string message) : base(message) { }
    public SdkNotFoundException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when an SDK component installation fails.</summary>
public sealed class SdkInstallException : RuntimeException
{
    public SdkInstallException(string message) : base(message) { }
    public SdkInstallException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when a downloaded file fails checksum verification.</summary>
public sealed class DownloadVerificationException : RuntimeException
{
    public DownloadVerificationException(string message) : base(message) { }
}

/// <summary>Thrown when the emulator fails to start or boot.</summary>
public sealed class EmulatorStartException : RuntimeException
{
    public EmulatorStartException(string message) : base(message) { }
    public EmulatorStartException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when an adb command fails.</summary>
public sealed class AdbException : RuntimeException
{
    public AdbException(string message) : base(message) { }
    public AdbException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when the Android device does not finish booting in time.</summary>
public sealed class BootTimeoutException : RuntimeException
{
    public BootTimeoutException(string message) : base(message) { }
}

/// <summary>Thrown when persistent configuration cannot be read or written.</summary>
public sealed class ConfigurationException : RuntimeException
{
    public ConfigurationException(string message) : base(message) { }
    public ConfigurationException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>Thrown when a required host capability (virtualization, WHPX, ...) is missing.</summary>
public sealed class CapabilityException : RuntimeException
{
    public CapabilityException(string message) : base(message) { }
}
