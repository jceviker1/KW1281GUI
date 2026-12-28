using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace Kw1281Mobile.App;

internal enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Installing, CheckFailed, InstallFailed }

/// <summary>A published version of the app that is newer than this one.</summary>
internal sealed record Release(Version Version, Uri Download);

/// <summary>
/// Looks for a newer app on the project's GitHub releases page and hands it to Android to install.
/// Android refuses anything that is not signed with the same key as this copy.
/// </summary>
internal sealed class Updater
{
    /// <summary>The file name every release uses. Installed copies look for it, so it must not change.</summary>
    internal const string FileName = "KW1281-Car-Check.apk";
    private const string Releases = "https://api.github.com/repos/jceviker1/KW1281GUI/releases?per_page=20";

    private readonly IPhone _phone;
    private readonly HttpMessageHandler? _handler;
    private Release? _release;

    internal Updater(IPhone phone, HttpMessageHandler? handler = null)
    {
        _phone = phone;
        _handler = handler;
        phone.InstallEnded += installed => Dispatcher.UIThread.Post(() =>
            Set(installed ? UpdateState.Idle : UpdateState.InstallFailed));
    }

    internal static Version Current { get; } = Plain(typeof(Updater).Assembly.GetName().Version!);

    internal UpdateState State { get; private set; }
    internal Version? NewVersion => _release?.Version;
    internal int Percent { get; private set; }

    /// <summary>Raised on the thread that called <see cref="Check"/> or <see cref="Install"/>.</summary>
    internal event Action? Changed;

    /// <param name="quiet">Do not mention it if the phone is offline, which is normal at a car.</param>
    internal async Task Check(bool quiet)
    {
        if (State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing)
        {
            return;
        }
        Set(UpdateState.Checking);
        try
        {
            using var http = Client();
            http.Timeout = TimeSpan.FromSeconds(20);
            _release = FindNewer(await http.GetStringAsync(Releases), Current);
            Set(_release != null ? UpdateState.Available : UpdateState.UpToDate);
        }
        catch (Exception)
        {
            Set(quiet ? UpdateState.Idle : UpdateState.CheckFailed);
        }
    }

    internal async Task Install()
    {
        if (_release is not { } release || State is UpdateState.Downloading or UpdateState.Installing)
        {
            return;
        }
        Percent = 0;
        Set(UpdateState.Downloading);
        try
        {
            var file = Path.Combine(_phone.CacheFolder, FileName);
            using (var http = Client())
            {
                http.Timeout = Timeout.InfiniteTimeSpan; // The download has its own limit for silence.
                await Download(http, release.Download, file);
            }
            Set(UpdateState.Installing);
            await Task.Run(() => _phone.InstallApp(file));
        }
        catch (Exception)
        {
            Set(UpdateState.InstallFailed);
        }
    }

    private async Task Download(HttpClient http, Uri address, string file)
    {
        using var silence = new CancellationTokenSource();
        silence.CancelAfter(TimeSpan.FromSeconds(30));
        using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, silence.Token);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;
        await using var from = await response.Content.ReadAsStreamAsync(silence.Token);
        await using var to = File.Create(file);
        var buffer = new byte[81920];
        long done = 0;
        int count;
        while ((count = await from.ReadAsync(buffer, silence.Token)) > 0)
        {
            silence.CancelAfter(TimeSpan.FromSeconds(30));
            await to.WriteAsync(buffer.AsMemory(0, count));
            done += count;
            if (total > 0 && (int)(done * 100 / total.Value) is var percent && percent != Percent)
            {
                Percent = percent;
                Changed?.Invoke();
            }
        }
        if (total != null && done != total)
        {
            throw new IOException("The download is incomplete.");
        }
    }

    /// <summary>
    /// The newest release that has an Android app and is newer than <paramref name="current"/>. The desktop
    /// app is published on the same page, so a release without an Android app is possible.
    /// </summary>
    internal static Release? FindNewer(string json, Version current)
    {
        Release? newest = null;
        using var document = JsonDocument.Parse(json);
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() ||
                !Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var parsed))
            {
                continue;
            }
            var version = Plain(parsed);
            if (version <= current || version <= newest?.Version)
            {
                continue;
            }
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() == FileName &&
                    Uri.TryCreate(asset.GetProperty("browser_download_url").GetString(), UriKind.Absolute, out var address) &&
                    address.Scheme == Uri.UriSchemeHttps)
                {
                    newest = new Release(version, address);
                }
            }
        }
        return newest;
    }

    // 1.2 and 1.2.0.0 are the same version to people, but not to System.Version.
    private static Version Plain(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private HttpClient Client()
    {
        var http = _handler != null ? new HttpClient(_handler, false) : new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KW1281-Car-Check"); // GitHub refuses requests without one.
        return http;
    }

    private void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
