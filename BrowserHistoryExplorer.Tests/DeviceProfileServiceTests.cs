using System.IO;
using BrowserHistoryExplorer.Services;

namespace BrowserHistoryExplorer.Tests;

public sealed class DeviceProfileServiceTests
{
    [Fact]
    public void GetProfiles_UsesActualFolderNamesAndExcludesSharedAndTemplateFolders()
    {
        var root = Directory.CreateTempSubdirectory("BrowserHistoryExplorerProfiles-").FullName;
        try
        {
            foreach (var name in new[] { "zoe", "Amy.DOMAIN", "localadmin", "Public", "Default", "Default User", "All Users" })
            {
                Directory.CreateDirectory(Path.Combine(root, name));
            }
            File.WriteAllText(Path.Combine(root, "desktop.ini"), "");

            Assert.Equal(["Amy.DOMAIN", "localadmin", "zoe"], DeviceProfileService.GetProfilesFromDirectory(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void GetProfiles_ReportsAnUnavailableDirectoryInsteadOfReturningAnEmptyList()
    {
        Assert.Throws<DirectoryNotFoundException>(() =>
            DeviceProfileService.GetProfilesFromDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())));
    }
}
