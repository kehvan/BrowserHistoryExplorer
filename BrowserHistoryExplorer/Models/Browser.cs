namespace BrowserHistoryExplorer.Models;

/// <summary>A Chromium-based browser and where its default profile lives under AppData\Local.</summary>
public sealed record Browser(string Name, string ProfilePath)
{
    public static readonly Browser Chrome = new("Google Chrome", @"Google\Chrome\User Data\Default");
    public static readonly Browser Edge = new("Microsoft Edge", @"Microsoft\Edge\User Data\Default");

    public static IReadOnlyList<Browser> All { get; } = [Chrome, Edge];
}
