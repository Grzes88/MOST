using System.Collections;
using System.Globalization;
using System.Reflection;
using Most.Core.Errors;
using Most.Infrastructure.Localization;

namespace Most.UnitTests.Localization;

/// <summary>
/// Every message code in <c>Most.Core.Errors</c> has a translation in every language,
/// and no language has translations for codes that no longer exist.
/// </summary>
public sealed class TranslationCompletenessTests
{
    private const string SatelliteAssemblyName = "Most.Infrastructure.resources.dll";

    public static TheoryData<string> Languages()
    {
        var data = new TheoryData<string> { "pl" };
        foreach (var directory in Directory.GetDirectories(AppContext.BaseDirectory))
        {
            if (File.Exists(Path.Combine(directory, SatelliteAssemblyName)))
            {
                data.Add(Path.GetFileName(directory));
            }
        }

        return data;
    }

    [Fact]
    public void ThereIsAtLeastOneTranslation()
        => Languages().Count.ShouldBeGreaterThan(1);

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryCode_HasTranslation(string language)
    {
        var keys = ResourceKeys(language);

        var missing = MessageCodes().Where(code => !keys.Contains(code)).Order().ToList();

        missing.ShouldBeEmpty($"Missing translations in '{language}'.");
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryTranslation_HasCode(string language)
    {
        var codes = MessageCodes().ToHashSet();

        var unused = ResourceKeys(language).Where(key => !codes.Contains(key)).Order().ToList();

        unused.ShouldBeEmpty($"Translations without a code in '{language}'.");
    }

    private static IEnumerable<string> MessageCodes()
        => typeof(CommonErrors).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: true, IsSealed: true, Namespace: "Most.Core.Errors" })
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f is { IsLiteral: true, IsInitOnly: false } && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!);

    private static HashSet<string> ResourceKeys(string language)
    {
        // "pl" is the neutral language (Messages.resx); others are satellite assemblies.
        var culture = language == "pl" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
        var set = MessageLocalizer.Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false);

        set.ShouldNotBeNull($"No resources for '{language}'.");

        return set.Cast<DictionaryEntry>().Select(e => (string)e.Key).ToHashSet();
    }
}
