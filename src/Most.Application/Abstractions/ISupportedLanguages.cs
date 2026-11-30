namespace Most.Application.Abstractions;

/// <summary>The languages with translations, from configuration (adding a language needs no code change).</summary>
public interface ISupportedLanguages
{
    bool IsSupported(string language);
}
