using BrowserHistoryExplorer.Models;
using BrowserHistoryExplorer.Services;

namespace BrowserHistoryExplorer.Tests;

public class HistoryLocationTests
{
    [Fact]
    public void GetHistoryPath_PointsAtTheDefaultProfileOnTheDevicesAdminShare()
    {
        Assert.Equal(
            @"\\workstation-01\c$\Users\sample.user\AppData\Local\Google\Chrome\User Data\Default\History",
            HistoryLocation.GetHistoryPath(" workstation-01 ", "sample.user", Browser.Chrome));

        Assert.Equal(
            @"\\workstation-01\c$\Users\sample.user\AppData\Local\Microsoft\Edge\User Data\Default\History",
            HistoryLocation.GetHistoryPath("workstation-01", "sample.user", Browser.Edge));
    }

    [Theory]
    [InlineData("", "sample.user")]
    [InlineData("workstation-01", "   ")]
    [InlineData(@"workstation-01\d$", "sample.user")]
    [InlineData("workstation-01", "..")]
    [InlineData("workstation-01", @"EXAMPLE\sample.user")]
    public void GetHistoryPath_RejectsNamesThatWouldChangeThePath(string device, string user)
    {
        Assert.Throws<ArgumentException>(() => HistoryLocation.GetHistoryPath(device, user, Browser.Chrome));
    }
}
