using System.Text.Json;
using StartFlowBridge.Input;

namespace StartFlowBridge.Configuration;

public static class SettingsLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static AppSettings Load(string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        var settings = new AppSettings();
        if (File.Exists(path))
        {
            var json = File.ReadAllText(path);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }

        Validate(settings);
        return settings;
    }

    private static void Validate(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.FlowProcessName))
        {
            throw new InvalidDataException("FlowProcessName must not be empty.");
        }

        settings.FlowProcessName = Path.GetFileNameWithoutExtension(settings.FlowProcessName.Trim());
        if (string.IsNullOrWhiteSpace(settings.FlowProcessName))
        {
            throw new InvalidDataException("FlowProcessName must contain an executable name.");
        }

        settings.FlowShowTimeoutMs = Math.Clamp(settings.FlowShowTimeoutMs, 250, 3000);
        settings.StartDismissTimeoutMs = Math.Clamp(settings.StartDismissTimeoutMs, 100, 1000);
        settings.MaxBufferedEvents = Math.Clamp(settings.MaxBufferedEvents, 1, 4096);

        if (!HotkeyParser.TryParse(settings.FlowHotkey, out _, out var error))
        {
            throw new InvalidDataException($"FlowHotkey is invalid: {error}");
        }
    }
}
