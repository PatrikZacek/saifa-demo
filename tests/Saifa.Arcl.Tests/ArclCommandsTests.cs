using Xunit;
using Saifa.Arcl;

namespace Saifa.Arcl.Tests;

public sealed class ArclCommandsTests
{
    [Fact]
    public void Transport_uses_the_original_priorities() =>
        Assert.Equal("queuePickupDropoff storage line 10 20 SAIFA_1", ArclCommands.QueuePickupDropoff("storage", "line", "SAIFA_1"));

    [Fact]
    public void Dropoff_queues_a_single_goal() => Assert.Equal("queueDropoff storage", ArclCommands.QueueDropoff("storage"));

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    public void Goals_with_spaces_are_refused(string goal) =>
        Assert.Throws<ArgumentException>(() => ArclCommands.QueueDropoff(goal));
}
