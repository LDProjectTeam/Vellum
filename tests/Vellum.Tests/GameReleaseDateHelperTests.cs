using System;
using Vellum.Core.Helpers;
using Xunit;

namespace Vellum.Tests
{
    public class GameReleaseDateHelperTests
    {
        [Theory]
        [InlineData("10 Dec, 2020", 2020, 12, 10)]
        [InlineData("2016-10-28", 2016, 10, 28)]
        [InlineData("28.10.2016", 2016, 10, 28)]
        [InlineData("2016", 2016, 1, 1)]
        [InlineData("Q4 2024", 2024, 1, 1)]
        public void Parse_reads_official_dates_and_years(string value, int year, int month, int day)
        {
            var parsed = GameReleaseDateHelper.Parse(value);

            Assert.NotNull(parsed);
            Assert.Equal(new DateTime(year, month, day), parsed!.Value);
        }

        [Theory]
        [InlineData("The Witcher 3: Wild Hunt / Ведьмак 3: Дикая Охота [v 4.04] (2015) PC | GOG", 2015)]
        [InlineData("Cyberpunk 2077 (2020) PC | RePack", 2020)]
        [InlineData("Some Game (2014-10-28) [Portable]", 2014)]
        [InlineData("Some Game [2019] PC", 2019)]
        public void FromReleaseTitle_uses_the_bracketed_game_year(string title, int year)
        {
            var parsed = GameReleaseDateHelper.FromReleaseTitle(title);

            Assert.NotNull(parsed);
            Assert.Equal(year, parsed!.Value.Year);
        }

        [Theory]
        [InlineData("Cyberpunk 2077")]
        [InlineData("Battlefield 1942")]
        [InlineData("Game [v 1.0.3] [Portable]")]
        [InlineData("")]
        [InlineData(null)]
        public void FromReleaseTitle_ignores_years_that_are_part_of_the_name_or_version(string? title)
        {
            Assert.Null(GameReleaseDateHelper.FromReleaseTitle(title));
        }

        [Fact]
        public void Resolve_prefers_official_then_catalog_then_title_year()
        {
            var official = new DateTime(2020, 12, 10);

            Assert.Equal(official, GameReleaseDateHelper.Resolve(official, "2016-10-28", "Game (2015)"));
            Assert.Equal(new DateTime(2016, 10, 28), GameReleaseDateHelper.Resolve(null, "2016-10-28", "Game (2015)"));
            Assert.Equal(new DateTime(2015, 1, 1), GameReleaseDateHelper.Resolve(null, null, "Game (2015)"));
            Assert.Null(GameReleaseDateHelper.Resolve(null, null, "Cyberpunk 2077"));
        }
    }
}
