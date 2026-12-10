using FullTimeAPI.Models;
using FullTimeAPI.Services.Interfaces;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;

namespace FullTimeAPI.Services
{
    /// <summary>
    /// Per-match data. The results listing gives a fixture id per match, and
    /// displayFixture.html?id= carries an "Additional Stats" table listing
    /// goals and assists with the minute they happened — that is the only place
    /// this league publishes actual scorers, so it is the source for real
    /// weekly attribution.
    /// </summary>
    public class FixtureStatsService : IFixtureStatsService
    {
        private readonly IPageFetcher _pageFetcher;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<FixtureStatsService> _logger;
        private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(10);

        private const string BaseUrl = "https://fulltime.thefa.com";
        private const string LeagueId = "9057188";

        public FixtureStatsService(IPageFetcher pageFetcher, IMemoryCache memoryCache, ILogger<FixtureStatsService> logger)
        {
            _pageFetcher = pageFetcher ?? throw new ArgumentNullException(nameof(pageFetcher));
            _memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<List<FixtureStat>> GetFixtureStats(string fixtureId)
        {
            if (string.IsNullOrWhiteSpace(fixtureId))
                throw new ArgumentException("Fixture ID cannot be empty", nameof(fixtureId));

            var cacheKey = $"FixtureStats-{fixtureId}";
            if (_memoryCache.TryGetValue(cacheKey, out List<FixtureStat> cached) && cached != null)
                return cached;

            var url = $"{BaseUrl}/displayFixture.html?id={Uri.EscapeDataString(fixtureId)}";
            var result = await _pageFetcher.GetHtmlAsync(url);
            if (!result.IsSuccess)
            {
                _logger.LogWarning("displayFixture {FixtureId} returned {Status}", fixtureId, result.StatusCode);
                return new List<FixtureStat>();
            }

            var stats = ParseStats(result.Content);
            if (stats.Count > 0)
                _memoryCache.Set(cacheKey, stats, DateTimeOffset.Now.Add(_cacheDuration));
            return stats;
        }

        /// <summary>
        /// The Additional Stats table is the only one on the page with columns
        /// Time / Team / Player / Stat / Value. Rows are picked by that shape —
        /// an optional minute, a team, a player, a stat name and an integer —
        /// so a class rename cannot break the parse.
        /// </summary>
        private static List<FixtureStat> ParseStats(string html)
        {
            var stats = new List<FixtureStat>();
            if (string.IsNullOrEmpty(html)) return stats;

            var document = new HtmlDocument();
            document.LoadHtml(html);

            foreach (var tr in document.DocumentNode.SelectNodes("//table//tr") ?? new HtmlNodeCollection(null))
            {
                var cells = tr.SelectNodes("./td|./th");
                if (cells == null || cells.Count < 4) continue;

                var values = cells.Select(c => Helpers.NormalizeText(c.InnerText)).ToList();
                if (values.Count == 4)
                {
                    // Four columns (no minute column rendered): team, player, stat, value.
                    values.Insert(0, string.Empty);
                }

                var time = values[0];
                var team = values[1];
                var player = values[2];
                var stat = values[3];
                if (!int.TryParse(values[4], out var value)) continue;
                if (string.IsNullOrEmpty(player) || string.IsNullOrEmpty(stat)) continue;
                if (stat.Equals("Stat", StringComparison.OrdinalIgnoreCase)) continue;

                stats.Add(new FixtureStat
                {
                    Time = time,
                    Team = team,
                    Player = player,
                    Stat = stat,
                    Value = value,
                });
            }

            return stats;
        }
    }
}
