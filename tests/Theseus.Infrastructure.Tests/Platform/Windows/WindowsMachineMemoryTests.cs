using Theseus.Infrastructure.Platform.Windows;
using Theseus.Model.Locks;

namespace Theseus.Tests.Locks;

[TestFixture]
public class WindowsMachineMemoryTests
{
    [Test]
    public void Read_GivesFreeMemory_WithinTheTotal()
    {
        MemoryReading? reading = new WindowsMachineMemory().Read();

        Assert.That(reading, Is.Not.Null);
        Assert.That(reading!.FreeBytes, Is.GreaterThan(0));
        Assert.That(reading.FreeBytes, Is.LessThanOrEqualTo(reading.TotalBytes));
    }

    [Test]
    public void Biggest_ListsTheLargestFirst()
    {
        IReadOnlyList<MemoryConsumer> biggest = new WindowsMachineMemory().Biggest(3);

        Assert.That(biggest, Has.Count.EqualTo(3));
        Assert.That(biggest.Select(consumer => consumer.Bytes), Is.Ordered.Descending);
    }
}
