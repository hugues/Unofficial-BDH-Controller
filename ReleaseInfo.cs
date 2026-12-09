using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace User.BDHExternalControls
{
    [DataContract]
    internal sealed class ReleaseInfo
    {
        internal const string InstallerName = "BDHEnhancedControls-Setup.exe";
        private const string DownloadPrefix =
            "/hugues/Unofficial-BDH-Controller/releases/download/";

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
            if (Assets == null) return null;
            foreach (var asset in Assets)
            {
                Uri url;
                if (asset != null && asset.Name == InstallerName && asset.State == "uploaded" &&
                    Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out url) &&
                    url.Scheme == Uri.UriSchemeHttps && url.Host == "github.com" &&
                    url.AbsolutePath.StartsWith(DownloadPrefix, StringComparison.Ordinal) &&
                    url.AbsolutePath.EndsWith("/" + InstallerName, StringComparison.Ordinal) &&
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
