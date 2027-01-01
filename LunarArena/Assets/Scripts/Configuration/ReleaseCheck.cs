using System;
using UnityEngine;

namespace Lunar.Settings
{
    internal static class ReleaseCheck
    {
        [Serializable]
        private sealed class Release
        {
            public string tag_name = "";
            public bool draft = true;
            public bool prerelease = true;
        }

        internal static Version Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var release = new Release();
            try { JsonUtility.FromJsonOverwrite(json, release); }
            catch (ArgumentException) { return null; }
            return release.draft || release.prerelease ? null : ParseTag(release.tag_name);
        }

        private static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag) || tag[0] != 'v' || tag.Length > 33) return null;
            string number = tag.Substring(1);
            return Version.TryParse(number, out var version) && version.Build >= 0 &&
                version.Revision < 0 && version.ToString() == number ? version : null;
        }

        internal static bool IsNewer(Version latest, string installed) =>
            latest != null && Version.TryParse(installed, out var current) && latest > current;

        // An empty result also throttles automatic retries when the player is offline.
        internal static string Cache(long time, Version latest) =>
            time + "|" + (latest == null ? "" : "v" + latest);

        internal static bool TryCached(string cache, long now, out Version latest)
        {
            latest = null;
            if (string.IsNullOrEmpty(cache)) return false;
            string[] parts = cache.Split('|');
            if (parts.Length != 2 || !long.TryParse(parts[0], out long time) ||
                time <= 0 || time > now || now - time >= 86400) return false;
            latest = ParseTag(parts[1]);
            return parts[1] == "" || latest != null;
        }
    }
}
