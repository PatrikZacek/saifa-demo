using Xunit;
using Saifa.Fleet;

namespace Saifa.Fleet.Tests;

public sealed class QueueUpdateTests
{
    [Fact]
    public void Fleet_manager_line_is_parsed()
    {
        Assert.True(QueueUpdate.TryParse("QueueUpdate: DROPOFF12 SAIFA_3 20 InProgress Driving Goal \"line\" \"R2\" 01/08/2019 10:23:16 0", out var update));
        Assert.Equal(new QueueUpdate("DROPOFF12", "SAIFA_3", 20, "InProgress", "Driving", "line", "R2"), update);
        Assert.True(update.IsDropoff);
    }

    [Fact]
    public void Unassigned_robot_is_none() =>
        Assert.Null(Parse("QueueUpdate: PICKUP11 SAIFA_3 10 Pending None Goal \"storage\" \"None\" 01/08/2019 10:23:16 0").Robot);

    [Fact]
    public void Goal_names_may_contain_spaces() =>
        Assert.Equal("dock 2", Parse("QueueUpdate: DROPOFF1 J1 20 Pending None Goal \"dock 2\" \"None\" x y 0").Goal);

    [Theory]
    [InlineData("Status: Parked")]
    [InlineData("QueueUpdate: PICKUP1 J1 high Pending None Goal \"a\" \"None\"")]
    [InlineData("QueueUpdate: PICKUP1 J1 10 Pending")]
    public void Other_lines_are_ignored(string line) => Assert.False(QueueUpdate.TryParse(line, out _));

    private static QueueUpdate Parse(string line)
    {
        Assert.True(QueueUpdate.TryParse(line, out var update));
        return update;
    }
}
