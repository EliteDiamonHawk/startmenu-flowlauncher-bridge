using StartFlowBridge.Input;
using StartFlowBridge.Native;

namespace StartFlowBridge.Tests;

[TestClass]
public sealed class ModifierTrackerTests
{
    [TestMethod]
    public void PhysicalModifiersAreTrackedIndependently()
    {
        var tracker = new ModifierTracker();

        tracker.Update(NativeConstants.VK_LSHIFT, isKeyUp: false);
        tracker.Update(NativeConstants.VK_RCONTROL, isKeyUp: false);

        Assert.IsTrue(tracker.IsHeld(PhysicalModifiers.LeftShift));
        Assert.IsTrue(tracker.IsHeld(PhysicalModifiers.RightControl));
        Assert.IsTrue(tracker.IsCtrlAltOrWindowsHeld());

        tracker.Update(NativeConstants.VK_RCONTROL, isKeyUp: true);
        Assert.IsFalse(tracker.IsHeld(PhysicalModifiers.RightControl));
        Assert.IsTrue(tracker.IsHeld(PhysicalModifiers.LeftShift));
    }
}
