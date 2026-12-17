using System.IO;

namespace BrowserHistoryExplorer.Services;

public static class DeviceProfileService
{
    public static List<string> GetProfiles(string deviceName) =>
        GetProfilesFromDirectory(HistoryLocation.GetUsersPath(deviceName));

    public static List<string> GetProfilesFromDirectory(string usersPath) =>
        new DirectoryInfo(usersPath).EnumerateDirectories()
            .Where(directory => (directory.Attributes & FileAttributes.ReparsePoint) == 0
                && !SpecialFolders.Contains(directory.Name))
            .Select(directory => directory.Name)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static readonly HashSet<string> SpecialFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Public", "Default", "Default User", "All Users",
    };
}
