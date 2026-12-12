using Xunit;
using Saifa.Arcl;

namespace Saifa.Arcl.Tests;

public sealed class DeviceCommandTests
{
    [Theory]
    [InlineData("storage_0_open", "storage", 0, true)]
    [InlineData("line_1_close", "line", 1, false)]
    [InlineData("storage_open", "storage", 0, true)]
    [InlineData(" storage_close ", "storage", 0, false)]
    [InlineData("Storage_2_OPEN", "Storage", 2, true)]
    public void Robot_requests_are_parsed(string line, string device, int output, bool open)
    {
        Assert.True(DeviceCommand.TryParse(line, out var command));
        Assert.Equal(new DeviceCommand(device, output, open), command);
    }

    [Theory]
    [InlineData("Status: Going to storage_open")]
    [InlineData("storage")]
    [InlineData("storage_0_toggle")]
    [InlineData("storage_x_open")]
    [InlineData("storage_-1_open")]
    [InlineData("a_b_0_open")]
    [InlineData("")]
    public void Other_lines_are_not_requests(string line) => Assert.False(DeviceCommand.TryParse(line, out _));

    [Fact]
    public void Text_form_names_the_output() => Assert.Equal("storage_0_open", new DeviceCommand("storage", 0, true).ToString());
}
