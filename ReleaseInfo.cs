using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace User.BDHEnhancedControls
{
    [DataContract]
    internal sealed class ReleaseInfo
    {
        internal const string InstallerNamePrefix = "BDH-ActiveShifter-EnhancedControls-";
        internal const string InstallerNameSuffix = "-Setup.exe";
        private const string DownloadPrefix =
            "/hugues/bdh-activeshifter-enhancedcontrols/releases/download/";

        [DataMember(Name = "tag_name")]
        public string TagName { get; set; }

        [DataMember(Name = "assets")]
        public ReleaseAsset[] Assets { get; set; }

        internal static ReleaseInfo Parse(string json)
        {
            var serializer = new DataContractJsonSerializer(typeof(ReleaseInfo));
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (ReleaseInfo)serializer.ReadObject(stream);
        }

        internal static bool TryParseVersion(string value, out Version version)
        {
            version = null;
            Version parsed;
            if (string.IsNullOrWhiteSpace(value) ||
                !Version.TryParse(value.Trim().TrimStart('v', 'V'), out parsed))
                return false;

            version = new Version(parsed.Major, parsed.Minor,
                Math.Max(0, parsed.Build), Math.Max(0, parsed.Revision));
            return true;
        }

        internal string InstallerUrl()
        {
            Version version;
            if (Assets == null || string.IsNullOrEmpty(TagName) || !TryParseVersion(TagName, out version))
                return null;
            string versionText = TagName.StartsWith("v", StringComparison.OrdinalIgnoreCase)
                ? TagName.Substring(1) : TagName;
            foreach (char character in versionText)
            {
                if ((character < '0' || character > '9') && character != '.')
                    return null;
            }
            string installerName = InstallerNamePrefix + versionText + InstallerNameSuffix;
            string downloadPath = DownloadPrefix + TagName + "/" + installerName;
            foreach (var asset in Assets)
            {
                Uri url;
                if (asset != null && asset.Name == installerName && asset.State == "uploaded" &&
                    Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out url) &&
                    url.Scheme == Uri.UriSchemeHttps && url.Host == "github.com" &&
                    url.AbsolutePath == downloadPath &&
                    string.IsNullOrEmpty(url.Query) && string.IsNullOrEmpty(url.Fragment))
                    return url.AbsoluteUri;
            }
            return null;
        }

        internal string NewerInstallerUrl(string localVersion)
        {
            Version latest;
            Version local;
            return TryParseVersion(TagName, out latest) && TryParseVersion(localVersion, out local) && latest > local
                ? InstallerUrl()
                : null;
        }
    }

    [DataContract]
    internal sealed class ReleaseAsset
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "state")]
        public string State { get; set; }

        [DataMember(Name = "browser_download_url")]
        public string DownloadUrl { get; set; }
    }
}
