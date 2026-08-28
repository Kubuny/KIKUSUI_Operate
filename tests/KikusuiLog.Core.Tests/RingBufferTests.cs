using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class RingBufferTests
{
    [Fact]
    public void Empty_EnumeratesNothing()
    {
        var buffer = new RingBuffer<int>(3);
        Assert.Empty(buffer);
        Assert.Equal(0, buffer.Count);
    }

    [Fact]
    public void Add_KeepsChronologicalOrder_WhenNotFull()
    {
        var buffer = new RingBuffer<int>(5);
        buffer.Add(1);
        buffer.Add(2);
        buffer.Add(3);

        Assert.Equal(new[] { 1, 2, 3 }, buffer);
    }

    [Fact]
    public void Add_DropsOldest_WhenOverCapacity()
    {
        var buffer = new RingBuffer<int>(3);
        buffer.Add(1);
        buffer.Add(2);
        buffer.Add(3);
        buffer.Add(4);
        buffer.Add(5);

        Assert.Equal(new[] { 3, 4, 5 }, buffer);
        Assert.Equal(3, buffer.Count);
    }

    [Fact]
    public void Clear_EmptiesBuffer()
    {
        var buffer = new RingBuffer<int>(3);
        buffer.Add(1);
        buffer.Add(2);
        buffer.Clear();

        Assert.Empty(buffer);
        buffer.Add(9);
        Assert.Equal(new[] { 9 }, buffer);
    }
}
