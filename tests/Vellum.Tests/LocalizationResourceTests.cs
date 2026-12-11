using System.Text.RegularExpressions;
using System.Xml.Linq;
using Vellum.Core.Helpers;
using Xunit;

namespace Vellum.Tests;

public class LocalizationResourceTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly Regex Placeholder = new(@"\{(\d+)(?:[^}]*)\}", RegexOptions.Compiled);

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("uk")]
    public void LanguageDictionary_HasNoDuplicateOrEmptyEntries(string language)
    {
        var entries = Load(language);
        Assert.Equal(entries.Count, entries.Select(entry => entry.Key).Distinct().Count());
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value), entry.Key));
    }

    [Fact]
    public void LanguageDictionaries_HaveIdenticalKeysAndPlaceholders()
    {
        var english = Load("en");
        foreach (var language in new[] { "ru", "uk" })
        {
            var localized = Load(language);
            Assert.Equal(
                english.Select(entry => entry.Key).OrderBy(key => key),
                localized.Select(entry => entry.Key).OrderBy(key => key));

            foreach (var entry in english)
            {
                var localizedValue = localized[entry.Key];
                Assert.Equal(GetPlaceholders(entry.Value), GetPlaceholders(localizedValue));
            }
        }
    }

    [Fact]
    public void SettingsAndUpdaterKeys_AreLocalizedInEveryLanguage()
    {
        var required = new[]
        {
            "SettingsLauncherUpdateNoSource",
            "SettingsLauncherUpdateRestartQuestion",
            "SettingsLauncherUpdateUpToDate",
            "SettingsLauncherUpdateAvailableFormat",
            "SettingsLauncherUpdateDownloadingFormat",
            "SettingsLauncherUpdateVerifying",
            "SettingsLauncherUpdateReady",
            "SettingsLauncherUpdateApplying",
            "SettingsLauncherUpdateError",
            "SettingsSaveFailedFormat",
            "SettingsCacheClearBlockedActive",
            "SettingsCacheClearConfirmQuestion",
            "SettingsAutoCheckLauncherUpdatesTitle",
            "SettingsAutoDownloadLauncherUpdatesTitle",
            "SettingsCatalogFileFilter",
            "UpdateStatusChecking",
            "UpdatePhaseVerifying"
        };

        foreach (var language in new[] { "en", "ru", "uk" })
        {
            var entries = Load(language);
            Assert.All(required, key => Assert.True(entries.ContainsKey(key), $"{language} is missing {key}"));
        }
    }

    private static Dictionary<string, string> Load(string language)
    {
        var path = PathHelper.FindFileWalkingUp(
            Path.Combine("src", "Vellum.App", "Localization", $"Strings.{language}.xaml"));
        Assert.False(string.IsNullOrWhiteSpace(path), $"Could not find Strings.{language}.xaml");

        return XDocument.Load(path!)
            .Root!
            .Elements()
            .ToDictionary(
                element => element.Attribute(Xaml + "Key")!.Value,
                element => element.Value);
    }

    private static string GetPlaceholders(string value)
        => string.Join(",", Placeholder.Matches(value)
            .Select(match => match.Groups[1].Value)
            .OrderBy(index => index));
}
