using StartFlowBridge.Native;

namespace StartFlowBridge.Input;

[Flags]
internal enum HotkeyModifiers
{
    None = 0,
    Alt = 1 << 0,
    Control = 1 << 1,
    Shift = 1 << 2,
    Windows = 1 << 3
}

internal readonly record struct HotkeySpec(HotkeyModifiers Modifiers, ushort VirtualKey);

internal static class HotkeyParser
{
    public static bool TryParse(string? value, out HotkeySpec hotkey, out string error)
    {
        hotkey = default;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            error = "the hotkey is empty";
            return false;
        }

        var tokens = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
        {
            error = "include at least one modifier and one key, for example Alt+Space";
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        for (var index = 0; index < tokens.Length - 1; index++)
        {
            var modifier = tokens[index].ToUpperInvariant() switch
            {
                "ALT" => HotkeyModifiers.Alt,
                "CTRL" or "CONTROL" => HotkeyModifiers.Control,
                "SHIFT" => HotkeyModifiers.Shift,
                "WIN" or "WINDOWS" => HotkeyModifiers.Windows,
                _ => HotkeyModifiers.None
            };

            if (modifier == HotkeyModifiers.None)
            {
                error = $"unknown modifier '{tokens[index]}'";
                return false;
            }

            if ((modifiers & modifier) != 0)
            {
                error = $"modifier '{tokens[index]}' is repeated";
                return false;
            }

            modifiers |= modifier;
        }

        if (!TryParseKey(tokens[^1], out var virtualKey))
        {
            error = $"unknown key '{tokens[^1]}'";
            return false;
        }

        hotkey = new HotkeySpec(modifiers, virtualKey);
        return true;
    }

    private static bool TryParseKey(string token, out ushort virtualKey)
    {
        var normalized = token.Trim().ToUpperInvariant();
        if (normalized.Length == 1)
        {
            var character = normalized[0];
            if (character is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                virtualKey = character;
                return true;
            }
        }

        if (normalized.StartsWith('F') && int.TryParse(normalized[1..], out var functionNumber) && functionNumber is >= 1 and <= 24)
        {
            virtualKey = (ushort)(0x70 + functionNumber - 1);
            return true;
        }

        virtualKey = normalized switch
        {
            "SPACE" => NativeConstants.VK_SPACE,
            "TAB" => NativeConstants.VK_TAB,
            "ENTER" or "RETURN" => NativeConstants.VK_RETURN,
            "ESC" or "ESCAPE" => NativeConstants.VK_ESCAPE,
            "BACKSPACE" => NativeConstants.VK_BACK,
            "DELETE" => NativeConstants.VK_DELETE,
            "INSERT" => NativeConstants.VK_INSERT,
            "HOME" => NativeConstants.VK_HOME,
            "END" => NativeConstants.VK_END,
            "LEFT" => NativeConstants.VK_LEFT,
            "RIGHT" => NativeConstants.VK_RIGHT,
            "UP" => NativeConstants.VK_UP,
            "DOWN" => NativeConstants.VK_DOWN,
            "OEM_1" => NativeConstants.VK_OEM_1,
            "OEM_PLUS" => NativeConstants.VK_OEM_PLUS,
            "OEM_COMMA" => NativeConstants.VK_OEM_COMMA,
            "OEM_MINUS" => NativeConstants.VK_OEM_MINUS,
            "OEM_PERIOD" => NativeConstants.VK_OEM_PERIOD,
            "OEM_2" => NativeConstants.VK_OEM_2,
            "OEM_3" => NativeConstants.VK_OEM_3,
            "OEM_4" => NativeConstants.VK_OEM_4,
            "OEM_5" => NativeConstants.VK_OEM_5,
            "OEM_6" => NativeConstants.VK_OEM_6,
            "OEM_7" => NativeConstants.VK_OEM_7,
            "OEM_8" => NativeConstants.VK_OEM_8,
            _ => 0
        };

        return virtualKey != 0;
    }
}
