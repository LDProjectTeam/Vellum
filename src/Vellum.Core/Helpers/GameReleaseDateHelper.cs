using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Vellum.Core.Helpers
{
    /// <summary>
    /// Resolves the release date of the game itself. Tracker release dates
    /// ("when this repack/portable build was posted") are deliberately ignored:
    /// sorting by those would order old games by their newest repack instead of
    /// by the year the game actually came out.
    /// </summary>
    public static class GameReleaseDateHelper
    {
        private static readonly Regex YearOnlyPattern = new(
            @"^\s*(?<year>19[5-9]\d|20\d\d)\s*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex YearInTextPattern = new(
            @"(?<!\d)(?<year>19[5-9]\d|20\d\d)(?!\d)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex BracketContentPattern = new(
            @"[\(\[](?<value>[^\)\]]+)[\)\]]",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly string[] DateFormats =
        {
            "yyyy-MM-dd", "yyyy.MM.dd", "yyyy/MM/dd", "dd.MM.yyyy", "dd-MM-yyyy", "dd/MM/yyyy",
            "d MMM yyyy", "d MMMM yyyy", "d MMM, yyyy", "d MMMM, yyyy",
            "MMM d yyyy", "MMMM d yyyy", "MMM d, yyyy", "MMMM d, yyyy"
        };

        /// <summary>
        /// Parses an official release date such as Steam's "10 Dec, 2020" or a
        /// catalog value like "2016-10-28". Strings that only contain a year
        /// ("2016", "Q4 2024") fall back to January 1 of that year.
        /// </summary>
        public static DateTime? Parse(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var text = value.Trim();
            var yearOnly = YearOnlyPattern.Match(text);
            if (yearOnly.Success && int.TryParse(yearOnly.Groups["year"].Value, out var year))
                return new DateTime(year, 1, 1);

            if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces, out var exactDate))
            {
                return DateTime.SpecifyKind(exactDate.Date, DateTimeKind.Unspecified);
            }

            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var invariantDate))
                return DateTime.SpecifyKind(invariantDate.Date, DateTimeKind.Unspecified);

            if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out var localDate))
                return DateTime.SpecifyKind(localDate.Date, DateTimeKind.Unspecified);

            var yearInText = YearInTextPattern.Match(text);
            if (yearInText.Success && int.TryParse(yearInText.Groups["year"].Value, out year))
                return new DateTime(year, 1, 1);

            return null;
        }

        /// <summary>
        /// Extracts the game release year from a tracker title. Only bracketed
        /// years are trusted, so titles like "Cyberpunk 2077" are not mistaken
        /// for a 2077 release; "(2020)" in the release title is the real year.
        /// </summary>
        public static DateTime? FromReleaseTitle(string? rawTitle)
        {
            if (string.IsNullOrWhiteSpace(rawTitle))
                return null;

            foreach (Match match in BracketContentPattern.Matches(rawTitle))
            {
                var value = match.Groups["value"].Value.Trim();
                if (string.IsNullOrEmpty(value))
                    continue;

                // Ignore version tags such as "[v 4.04]" and keep looking for a year.
                if (!YearInTextPattern.IsMatch(value) && !YearOnlyPattern.IsMatch(value))
                    continue;

                var parsed = Parse(value);
                if (parsed.HasValue)
                    return parsed;
            }

            return null;
        }

        /// <summary>
        /// Resolves the most trustworthy game release date available:
        /// official store metadata first, then the catalog value, then the year
        /// embedded in the release title. Tracker publish dates are never used.
        /// </summary>
        public static DateTime? Resolve(DateTime? officialDate, string? catalogReleaseDate, string? rawTitle)
        {
            if (officialDate is DateTime official && official != DateTime.MinValue)
                return official;

            return Parse(catalogReleaseDate) ?? FromReleaseTitle(rawTitle);
        }
    }
}
