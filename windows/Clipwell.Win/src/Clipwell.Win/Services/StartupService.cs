using Microsoft.Win32;

namespace Clipwell.Win.Services;

/// <summary>
/// Launch-at-login via HKCU\Software\Microsoft\Windows\CurrentVersion\Run (no admin rights).
/// IsEnabled reads the registry so the settings UI reflects external edits.
/// </summary>
public sealed class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "CopyAll";
    private const string LegacyValueName = "Clipwell";

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string || key?.GetValue(LegacyValueName) is string;
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                key.SetValue(ValueName, $"\"{exePath}\"");
                key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            }
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            key.DeleteValue(LegacyValueName, throwOnMissingValue: false);
        }
    }
}
