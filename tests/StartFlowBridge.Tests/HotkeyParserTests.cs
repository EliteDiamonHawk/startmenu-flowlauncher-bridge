using StartFlowBridge.Input;
using StartFlowBridge.Native;

namespace StartFlowBridge.Tests;

[TestClass]
public sealed class HotkeyParserTests
{
    [TestMethod]
    public void ParsesConfiguredAltSpaceHotkey()
    {
        Assert.IsTrue(HotkeyParser.TryParse("Alt+Space", out var hotkey, out var error), error);
        Assert.AreEqual(HotkeyModifiers.Alt, hotkey.Modifiers);
        Assert.AreEqual(NativeConstants.VK_SPACE, hotkey.VirtualKey);
    }

    [TestMethod]
    public void RejectsUnknownModifiersAndKeys()
    {
        Assert.IsFalse(HotkeyParser.TryParse("Meta+Space", out _, out _));
        Assert.IsFalse(HotkeyParser.TryParse("Alt+NotAKey", out _, out _));
    }
}
