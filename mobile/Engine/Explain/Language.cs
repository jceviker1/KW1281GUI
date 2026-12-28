namespace Kw1281Mobile.Explain;

public enum Language { English, German }

/// <summary>The same text in both languages.</summary>
public readonly record struct Text(string En, string De)
{
    public string In(Language language) => language == Language.German ? De : En;
}
