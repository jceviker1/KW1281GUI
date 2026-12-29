using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Kw1281Mobile.App;

/// <summary>The license text of something this app includes. The texts are built into the app.</summary>
internal sealed record License(string Name, Assembly Assembly, string Resource)
{
    private const string Folder = "licenses/";
    private const int LinesPerPiece = 20;

    internal static License Greg { get; } =
        new("KW1281Test, Greg Menounos", typeof(DiagnosticRunner).Assembly, "LICENSE-KW1281Test.txt");

    /// <summary>Everything in the repository's licenses folder that belongs to this app, and the cable drivers.</summary>
    internal static IReadOnlyList<License> Libraries { get; } = typeof(License).Assembly.GetManifestResourceNames()
        .Where(r => r.StartsWith(Folder))
        .Select(r => new License(r[Folder.Length..^".txt".Length], typeof(License).Assembly, r))
        .Append(new License("usb-serial-for-android", typeof(DiagnosticRunner).Assembly, "LICENSE-usb-serial-for-android.txt"))
        .OrderBy(l => l.Name, System.StringComparer.OrdinalIgnoreCase)
        .ToList();

    internal string Read()
    {
        using var reader = new StreamReader(Assembly.GetManifestResourceStream(Resource)!);
        return reader.ReadToEnd().Trim();
    }

    /// <summary>The text cut into short pieces, for a list that only draws the visible ones.</summary>
    internal IReadOnlyList<string> Pieces() =>
        Read().Split('\n').Chunk(LinesPerPiece).Select(lines => string.Join('\n', lines)).ToList();
}
