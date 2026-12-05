namespace Most.Application.Abstractions;

/// <summary>The languages with translations, from configuration (adding a language needs no code change).</summary>
public interface ISupportedLanguages
{
    /// <summary>The language used when nothing else decides (e.g. a new workspace without a chosen language).</summary>
    string DefaultLanguage { get; }

    bool IsSupported(string language);
}
