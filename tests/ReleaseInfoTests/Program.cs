using System;
using User.BDHEnhancedControls;

internal static class Program
{
    private const string Name = "BDH-ActiveShifter-EnhancedControls-0.5.5.11-Setup.exe";
    private const string Url = "https://github.com/hugues/bdh-activeshifter-enhancedcontrols/releases/download/v0.5.5.11/" + Name;

    private static void Main()
    {
        var json = "{ \"tag_name\": \"v0.5.5.11\", \"assets\": [{ \"name\": \"" + Name + "\", \"state\": \"uploaded\", \"browser_download_url\": \"" + Url + "\" }] }";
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
        release.Assets[0].DownloadUrl = "https://example.com/" + Name;
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "untrusted download");
        release.Assets[0].DownloadUrl = Url.Replace("/v0.5.5.11/", "/v0.5.5.12/");
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "wrong release path");
        release.Assets[0].DownloadUrl = Url;
        release.Assets[0].Name = "BDH-ActiveShifter-EnhancedControls-0.5.5.12-Setup.exe";
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "wrong asset version");
        release.Assets[0].Name = Name;
        release.TagName = "vv0.5.5.11";
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "malformed tag");
        release.Assets = null;
        Assert(release.NewerInstallerUrl("0.5.5.10") == null, "missing assets");

        var current = ReleaseInfo.Parse(json.Replace("0.5.5.11", "0.7.2"));
        Assert(current.NewerInstallerUrl("0.7.1") == Url.Replace("0.5.5.11", "0.7.2"),
            "0.7.2 release installer");
        var next = ReleaseInfo.Parse(json.Replace("0.5.5.11", "0.7.3"));
        Assert(next.NewerInstallerUrl("0.7.2") == Url.Replace("0.5.5.11", "0.7.3"),
            "0.7.3 release installer");
        Assert(next.NewerInstallerUrl("0.7.3") == null, "0.7.3 is up to date");
        var release080 = ReleaseInfo.Parse(json.Replace("0.5.5.11", "0.8.0"));
        Assert(release080.NewerInstallerUrl("0.7.3") == Url.Replace("0.5.5.11", "0.8.0"),
            "0.8.0 release installer");
        Assert(release080.NewerInstallerUrl("0.8.0") == null, "0.8.0 is up to date");
        Console.WriteLine("Release information tests passed.");
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition) throw new Exception("Failed: " + name);
    }
}
