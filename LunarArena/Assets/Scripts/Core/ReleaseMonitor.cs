using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Lunar.Settings;
using UnityEngine;

public partial class LunarArena
{
    private const string UpdateCache = "LunarArena.LatestRelease";
    private enum UpdateStatus { Unknown, Checking, Offline, Current, Available }
    private UpdateStatus updateStatus;
    private Version latestRelease;
    private CancellationTokenSource updateRequest;
    private bool releaseFixture;
    private string fixtureTag, openedRelease;

    private bool UpdateAvailable => updateStatus == UpdateStatus.Available;
    private bool CanCacheRelease => !Application.isEditor && !RunMode.Automated && !guard.Silent &&
        !ReadOnly && saves.PrimarySlot && Array.IndexOf(Environment.GetCommandLineArgs(), "-lanWindow") < 0;

    private void CheckAtStartup()
    {
        if (preferences.manualUpdatesOnly || !CanCacheRelease) return;
        if (ReleaseCheck.TryCached(PlayerPrefs.GetString(UpdateCache), DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            out var cached))
            ShowRelease(cached);
        else
            CheckRelease();
    }

    private void CheckRelease()
    {
        if (updateStatus == UpdateStatus.Checking) return;
        if (releaseFixture)
        {
            ShowRelease(ReleaseCheck.Parse(fixtureTag == null ? null :
                "{\"tag_name\":\"" + fixtureTag + "\",\"draft\":false,\"prerelease\":false}"));
            return;
        }
        if (!RunMode.Automated && !guard.Silent) StartCoroutine(RequestRelease());
    }

    private IEnumerator RequestRelease()
    {
        updateStatus = UpdateStatus.Checking;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(7));
        updateRequest = timeout;
        // Leave DNS, TLS and response buffering off the Unity thread.
        var request = Task.Run(() => GitHubReleases.Download(timeout.Token));
        while (!request.IsCompleted) yield return null;
        updateRequest = null;
        if (request.IsFaulted) Debug.LogWarning("Release check failed: " + request.Exception.GetBaseException().GetType().Name);
        ShowRelease(request.Status == TaskStatus.RanToCompletion ? ReleaseCheck.Parse(request.Result) : null);
        if (!CanCacheRelease) yield break;
        try
        {
            PlayerPrefs.SetString(UpdateCache, ReleaseCheck.Cache(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), latestRelease));
            PlayerPrefs.Save();
        }
        catch (PlayerPrefsException) { Debug.LogWarning("Could not cache the latest release."); }
    }

    private void ShowRelease(Version version)
    {
        latestRelease = version;
        updateStatus = version == null ? UpdateStatus.Offline :
            ReleaseCheck.IsNewer(version, Application.version) ? UpdateStatus.Available : UpdateStatus.Current;
    }

    private void OpenRelease()
    {
        if (!UpdateAvailable) return;
        string url = GitHubReleases.PageFor(latestRelease);
        if (releaseFixture) openedRelease = url;
        else if (!RunMode.Automated && !guard.Silent) Application.OpenURL(url);
    }
}
