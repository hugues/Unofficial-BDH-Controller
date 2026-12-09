using System;
using User.BDHExternalControls;

internal static class Program
{
    private const string Url = "https://github.com/hugues/Unofficial-BDH-Controller/releases/download/v0.5.5.11/BDHEnhancedControls-Setup.exe";

    private static void Main()
    {
        var json = "{ \"tag_name\": \"v0.5.5.11\", \"assets\": [{ \"name\": \"BDHEnhancedControls-Setup.exe\", \"state\": \"uploaded\", \"browser_download_url\": \"" + Url + "\" }] }";
        var release = ReleaseInfo.Parse(json);
        Assert(release.NewerInstallerUrl("0.5.5.10") == Url, "newer release");
        Assert(release.NewerInstallerUrl("0.5.5.11") == null, "same release");
        Assert(release.NewerInstallerUrl("0.5.5.12") == null, "older release");
        release.TagName = "v0.5.5";
        Assert(release.NewerInstallerUrl("0.5.5.0") == null, "equivalent shortened version");
        release.TagName = "v0.5.5.11-rc1";
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "invalid version");
        release.TagName = "v0.5.5.11";
        release.Assets[0].State = "new";
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "unfinished asset");
        release.Assets[0].State = "uploaded";
        release.Assets[0].DownloadUrl = "https://example.com/BDHEnhancedControls-Setup.exe";
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "untrusted download");
        release.Assets = null;
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "missing assets");
        Console.WriteLine("Release information tests passed.");
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new Exception("Failed: " + name);
    }
}
