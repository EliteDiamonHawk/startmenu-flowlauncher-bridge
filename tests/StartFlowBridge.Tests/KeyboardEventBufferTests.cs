using StartFlowBridge.Input;

namespace StartFlowBridge.Tests;

[TestClass]
public sealed class KeyboardEventBufferTests
{
    [TestMethod]
    public void BufferPreservesOrderAndEnforcesMaximum()
    {
        var buffer = new KeyboardEventBuffer(2);
        var first = new BufferedKeyEvent(1, 2, 3, 4, 5);
        var second = new BufferedKeyEvent(6, 7, 8, 9, 10);
        var third = new BufferedKeyEvent(11, 12, 13, 14, 15);

        Assert.IsTrue(buffer.TryEnqueue(first));
        Assert.IsTrue(buffer.TryEnqueue(second));
        Assert.IsFalse(buffer.TryEnqueue(third));

        var drained = new List<BufferedKeyEvent>();
        Assert.AreEqual(2, buffer.DrainTo(drained));
        CollectionAssert.AreEqual(new[] { first, second }, drained);
        Assert.AreEqual(0, buffer.Count);
    }
}
