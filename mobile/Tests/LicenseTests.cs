using System.Linq;
using Kw1281Mobile.App;
using Xunit;

namespace Kw1281Mobile.Tests;

public class LicenseTests
{
    [Fact]
    public void GregsLicenseIsInTheApp()
    {
        Assert.Contains("Greg Menounos", License.Greg.Read());
        Assert.Contains("Permission is hereby granted", License.Greg.Read());
    }

    [Theory]
    [InlineData("AndroidX and Kotlin", "Apache License")]
    [InlineData("Avalonia", "AvaloniaUI OÜ")]
    [InlineData("MicroCom", "Nikita Tsukanov")]
    [InlineData("Microsoft .NET", ".NET Foundation")]
    [InlineData("Microsoft .NET for Android", ".NET Foundation")]
    [InlineData("SkiaSharp and HarfBuzzSharp", "Google")]
    [InlineData("usb-serial-for-android", "Permission is hereby granted")]
    public void EveryLibrarysLicenseIsInTheApp(string name, string text) =>
        Assert.Contains(text, License.Libraries.Single(l => l.Name == name).Read());

    [Fact]
    public void ShowingALicenseInPiecesLosesNothing() =>
        Assert.All(License.Libraries, l => Assert.Equal(l.Read(), string.Join('\n', l.Pieces())));
}
