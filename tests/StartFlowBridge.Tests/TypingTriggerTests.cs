using StartFlowBridge.Input;
using StartFlowBridge.Native;

namespace StartFlowBridge.Tests;

[TestClass]
public sealed class TypingTriggerTests
{
    [TestMethod]
    public void TextKeysAreTriggers()
    {
        Assert.IsTrue(TypingTrigger.IsTypingTrigger('A'));
        Assert.IsTrue(TypingTrigger.IsTypingTrigger('7'));
        Assert.IsTrue(TypingTrigger.IsTypingTrigger(0x60));
        Assert.IsTrue(TypingTrigger.IsTypingTrigger(NativeConstants.VK_OEM_2));
        Assert.IsTrue(TypingTrigger.IsTypingTrigger(NativeConstants.VK_SPACE));
    }

    [TestMethod]
    public void NavigationAndModifierKeysAreNotTriggers()
    {
        Assert.IsFalse(TypingTrigger.IsTypingTrigger(NativeConstants.VK_ESCAPE));
        Assert.IsFalse(TypingTrigger.IsTypingTrigger(NativeConstants.VK_TAB));
        Assert.IsFalse(TypingTrigger.IsTypingTrigger(NativeConstants.VK_LEFT));
        Assert.IsFalse(TypingTrigger.IsTypingTrigger(NativeConstants.VK_SHIFT));
        Assert.IsFalse(TypingTrigger.IsTypingTrigger(0x70));
    }
}
