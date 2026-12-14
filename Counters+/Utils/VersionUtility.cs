using Hive.Versioning;
using IPA.Loader;
using System.Collections;
using UnityEngine.Networking;
using Newtonsoft.Json;

namespace CountersPlus.Utils
{
    public class VersionUtility
    {
        public Version PluginVersion { get; private set; } = new Version("0.0.0");
        public Version BeatModsVersion { get; private set; } = new Version("0.0.0");
        public bool HasLatestVersion => PluginVersion >= BeatModsVersion;

        public VersionUtility()
        {
            // I could grab this straight from PluginMetadata but this is for cleanness.
            PluginVersion = PluginManager.GetPlugin("Counters+")?.HVersion ?? PluginVersion;

            // The update check is best-effort: it must never throw out of the constructor
            // (this object is injected into the settings UI).
            try
            {
                SharedCoroutineStarter.instance.StartCoroutine(GetBeatModsVersion());
            }
            catch (System.Exception e)
            {
                Plugin.Logger.Debug($"Could not start version check: {e.Message}");
            }
        }

        // NOTE: This is the legacy BeatMods v1 endpoint. The BeatMods rewrite removed it
        // (it now returns 404 NOT_FOUND), so this check is expected to fail; failures are
        // logged at Debug level only and BeatModsVersion stays at 0.0.0 (treated as up to date).
        private IEnumerator GetBeatModsVersion()
        {
            string responseText;
            using (UnityWebRequest www = UnityWebRequest.Get("https://beatmods.com/api/mods/37"))
            {
                www.SetRequestHeader("User-Agent", $"Counters+/{PluginVersion}");
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                {
                    Plugin.Logger.Debug($"Version check unavailable ({www.responseCode} {www.error}); skipping update check.");
                    yield break;
                }
                responseText = www.downloadHandler?.text;
            }

            Version latest = ParseLatestVerifiedVersion(responseText);
            if (latest is null) yield break;

            BeatModsVersion = latest;
            if (!HasLatestVersion) Plugin.Logger.Warn("Uh oh! We aren't up to date!");
        }

        private static Version ParseLatestVerifiedVersion(string json)
        {
            try
            {
                BeatmodsResult result = JsonConvert.DeserializeObject<BeatmodsResult>(json ?? string.Empty);
                BeatmodsModVersionResult[] versions = result?.mod?.versions;
                if (versions == null)
                {
                    Plugin.Logger.Debug("Version check returned no version info; skipping update check.");
                    return null;
                }
                foreach (BeatmodsModVersionResult versionResult in versions)
                {
                    if (versionResult == null || versionResult.status != "verified" || string.IsNullOrEmpty(versionResult.modVersion)) continue;
                    return new Version(versionResult.modVersion);
                }
                return null;
            }
            catch (System.Exception e)
            {
                Plugin.Logger.Debug($"Could not parse version info: {e.Message}");
                return null;
            }
        }


    }

    class BeatmodsResult
    {
        [JsonProperty("mod")] internal BeatmodsModResult mod;
    }

    class BeatmodsModResult
    {
        [JsonProperty("versions")] internal BeatmodsModVersionResult[] versions;
    }

    class BeatmodsModVersionResult
    {
        [JsonProperty("status")] internal string status;
        [JsonProperty("modVersion")] internal string modVersion;
    }
}
