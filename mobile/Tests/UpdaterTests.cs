using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BitFab.KW1281Test.Interface;
using Kw1281Mobile.App;
using Xunit;

namespace Kw1281Mobile.Tests;

public class UpdaterTests
{
    private static string Release(string tag, string file, bool draft = false, bool prerelease = false, string scheme = "https") =>
        $$"""{"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"assets":[{"name":"other.exe","browser_download_url":"https://x/other.exe"},{"name":"{{file}}","browser_download_url":"{{scheme}}://x/{{tag}}"}]}""";

    private static string? Find(string current, params string[] releases) =>
        Updater.FindNewer($"[{string.Join(",", releases)}]", Version.Parse(current))?.Version.ToString();

    [Fact]
    public void PicksTheNewestReleaseWithAnAndroidApp()
    {
        Assert.Equal("1.10.0", Find("0.2.0", Release("v1.9.0", Updater.FileName), Release("v1.10.0", Updater.FileName),
            Release("v1.11.0", "KW1281Gui-win-Setup.exe")));
    }

    [Fact]
    public void IgnoresWhatShouldNotBeInstalled()
    {
        Assert.Null(Find("1.0.1", Release("v1.0.1", Updater.FileName), Release("v1.0.0", Updater.FileName)));
        Assert.Null(Find("1.0.1", Release("v2.0.0", Updater.FileName, draft: true)));
        Assert.Null(Find("1.0.1", Release("v2.0.0", Updater.FileName, prerelease: true)));
        Assert.Null(Find("1.0.1", Release("v2.0.0", Updater.FileName, scheme: "http")));
        Assert.Null(Find("1.0.1", Release("nightly", Updater.FileName)));
        Assert.Null(Find("1.0.1"));
    }

    [Fact]
    public async Task DownloadsAndHandsOver()
    {
        var phone = new FakePhone();
        var updater = new Updater(phone, new FakeGitHub(new ByteArrayContent(new byte[200_000])));
        await updater.Check(quiet: true);
        Assert.Equal(UpdateState.Available, updater.State);
        await updater.Install();
        Assert.Equal(UpdateState.Installing, updater.State);
        Assert.Equal(200_000, phone.InstalledBytes);
        Assert.Equal(100, updater.Percent);
    }

    [Fact]
    public async Task BrokenDownloadIsNotInstalled()
    {
        var content = new ByteArrayContent(new byte[1000]);
        content.Headers.ContentLength = 5000;
        var phone = new FakePhone();
        var updater = new Updater(phone, new FakeGitHub(content));
        await updater.Check(quiet: true);
        await updater.Install();
        Assert.Equal(UpdateState.InstallFailed, updater.State);
        Assert.Null(phone.InstalledBytes);
        Assert.NotNull(updater.NewVersion); // Can be tried again.
    }

    [Theory]
    [InlineData(true, "Idle")]
    [InlineData(false, "CheckFailed")]
    public async Task OfflineIsOnlyMentionedWhenAsked(bool quiet, string state)
    {
        var updater = new Updater(new FakePhone(), new FakeGitHub(null));
        await updater.Check(quiet);
        Assert.Equal(state, updater.State.ToString());
    }

    private sealed class FakeGitHub(HttpContent? file) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            if (file == null) throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.RequestUri!.Host == "api.github.com"
                    ? new StringContent($"[{Release("v99.0.0", Updater.FileName)}]") : file
            });
        }
    }

    private sealed class FakePhone : IPhone
    {
        public long? InstalledBytes;
        public string CacheFolder { get; } = Directory.CreateTempSubdirectory().FullName;
        public void InstallApp(string file) => InstalledBytes = new FileInfo(file).Length;
        public event Action<bool>? InstallEnded { add { } remove { } }
        public CableState Cable => CableState.None;
        public string? CableName => null;
        public event Action? CableChanged { add { } remove { } }
        public void AskForCable() { }
        public IInterface OpenCable() => throw new NotSupportedException();
        public void ShowFile(string title, string file, string type, bool share) { }
        public void Share(string title, string text) { }
        public void KeepScreenOn(bool on) { }
        public string? LoadSetting(string name) => null;
        public void SaveSetting(string name, string value) { }
    }
}
