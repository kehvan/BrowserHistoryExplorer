using BrowserHistoryExplorer.Models;
using BrowserHistoryExplorer.Services;

namespace BrowserHistoryExplorer.Tests;

public class HistoryLocationTests
{
    [Fact]
    public void GetHistoryPath_PointsAtTheDefaultProfileOnTheDevicesAdminShare()
    {
        Assert.Equal(
            @"\\desktop-jeanett\c$\Users\jeanette\AppData\Local\Google\Chrome\User Data\Default\History",
            HistoryLocation.GetHistoryPath(" desktop-jeanett ", "jeanette", Browser.Chrome));

        Assert.Equal(
            @"\\desktop-jeanett\c$\Users\jeanette\AppData\Local\Microsoft\Edge\User Data\Default\History",
            HistoryLocation.GetHistoryPath("desktop-jeanett", "jeanette", Browser.Edge));
    }

    [Theory]
    [InlineData("", "jeanette")]
    [InlineData("desktop-jeanett", "   ")]
    [InlineData(@"desktop-jeanett\d$", "jeanette")]
    [InlineData("desktop-jeanett", "..")]
    [InlineData("desktop-jeanett", @"VALLEYPL\jeanette")]
    public void GetHistoryPath_RejectsNamesThatWouldChangeThePath(string device, string user)
    {
        Assert.Throws<ArgumentException>(() => HistoryLocation.GetHistoryPath(device, user, Browser.Chrome));
    }
}
