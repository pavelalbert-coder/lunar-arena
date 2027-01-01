using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

internal static class GitHubReleases
{
    private const string Repository = "pavelalbert-coder/lunar-arena";
    private const string Latest = "https://api.github.com/repos/" + Repository + "/releases/latest";

    internal static string PageFor(Version version) =>
        "https://github.com/" + Repository + "/releases/tag/v" + version;

    internal static async Task<string> Download(CancellationToken cancellation)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
        using var client = new HttpClient(handler) { MaxResponseContentBufferSize = 512 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LunarArena");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        using var response = await client.GetAsync(Latest, cancellation).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK) return null;
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}
