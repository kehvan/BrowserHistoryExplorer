using System.IO;
using BrowserHistoryExplorer.Models;

namespace BrowserHistoryExplorer.Services;

public static class HistoryLocation
{
    /// <summary>
    /// Builds the UNC path of a user's browser History file on a remote device,
    /// e.g. \\workstation-01\c$\Users\sample.user\AppData\Local\Google\Chrome\User Data\Default\History.
    /// </summary>
    public static string GetHistoryPath(string deviceName, string userName, Browser browser)
    {
        var user = ValidateName(userName, "user login name");
        return $@"{GetUsersPath(deviceName)}\{user}\AppData\Local\{browser.ProfilePath}\History";
    }

    public static string GetUsersPath(string deviceName) =>
        $@"\\{ValidateName(deviceName, "device name")}\c$\Users";

    private static string ValidateName(string? value, string description)
    {
        var name = value?.Trim() ?? "";
        if (name.Length == 0)
        {
            throw new ArgumentException($"Enter a {description}.");
        }

        if (name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"'{name}' is not a valid {description}.");
        }

        return name;
    }
}
