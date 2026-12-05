namespace StartFlowBridge.Configuration;

public sealed class AppSettings
{
    public string FlowProcessName { get; set; } = "Flow.Launcher";

    public string FlowHotkey { get; set; } = "Alt+Space";

    public int FlowShowTimeoutMs { get; set; } = 1000;

    public int StartDismissTimeoutMs { get; set; } = 250;

    public int MaxBufferedEvents { get; set; } = 128;

    public bool EnableLegacyShellExperienceHostFallback { get; set; } = true;
}
