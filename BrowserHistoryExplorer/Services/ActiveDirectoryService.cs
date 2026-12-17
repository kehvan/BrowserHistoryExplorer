using System.DirectoryServices;

namespace BrowserHistoryExplorer.Services;

/// <summary>Looks up computers and user logins in the current Active Directory domain.</summary>
public static class ActiveDirectoryService
{
    public static List<string> GetComputerNames() =>
        Search("(objectCategory=computer)", "name");

    public static List<string> GetUserLoginNames() =>
        Search("(&(objectCategory=person)(objectClass=user))", "sAMAccountName");

    private static List<string> Search(string filter, string attribute)
    {
        // PageSize enables paged results; without it AD truncates at 1000 entries.
        using var searcher = new DirectorySearcher(filter, [attribute]) { PageSize = 1000 };
        using var results = searcher.FindAll();

        var names = new List<string>();
        foreach (SearchResult result in results)
        {
            var values = result.Properties[attribute];
            if (values.Count > 0 && values[0] is string name)
            {
                names.Add(name);
            }
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }
}
