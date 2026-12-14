using System.Text.RegularExpressions;
using FullTimeAPI.Models;
using FullTimeAPI.Services.Interfaces;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;

namespace FullTimeAPI.Services
{
    /// <summary>
    /// Season stat leaders (apps, goals, assists, cards, minutes) from the
    /// FullTime statLeaders tables.
    ///
    /// The statLeaders URL needs a numeric season id, not a label. That id only
    /// exists in the season dropdown on an HTML page, so the first fetch here
    /// resolves the label to the id and the second fetch reads the table. Both
    /// go through the shared Playwright fetcher, which is the only client the
    /// site serves (plain HTTP and curl_cffi both get 403).
    /// </summary>
    public class StatisticsService : IStatisticsService
    {
        private readonly IPageFetcher _pageFetcher;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<StatisticsService> _logger;
        private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(30);

        private const string BaseUrl = "https://fulltime.thefa.com";
        private const string LeagueId = "9057188";
        private const int MaxPages = 10;
        private const int PageSize = 100;

        public StatisticsService(IPageFetcher pageFetcher, IMemoryCache memoryCache, ILogger<StatisticsService> logger)
        {
            _pageFetcher = pageFetcher ?? throw new ArgumentNullException(nameof(pageFetcher));
            _memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<StatLeaders> GetStatLeaders(string divisionId, string season)
        {
            if (string.IsNullOrWhiteSpace(divisionId))
                throw new ArgumentException("Division ID cannot be empty", nameof(divisionId));

            var cacheKey = $"StatLeaders-{divisionId}-{season ?? "current"}";
            if (_memoryCache.TryGetValue(cacheKey, out StatLeaders cached) && cached?.Rows?.Any() == true)
                return cached;

            var (seasonId, seasonLabel) = await ResolveSeason(divisionId, season);
            if (string.IsNullOrEmpty(seasonId))
            {
                _logger.LogWarning("No season id found for division {DivisionId} season {Season}", divisionId, season ?? "current");
                return new StatLeaders { DivisionId = divisionId, Season = season };
            }

            var rows = new List<StatLeader>();
            for (var page = 1; page <= MaxPages; page++)
            {
                var url = $"{BaseUrl}/statLeaders/{page}/{PageSize}.html"
                          + $"?selectedSeason={Uri.EscapeDataString(seasonId)}"
                          + "&selectedFixtureGroupAgeGroup=0"
                          + $"&selectedDivision={Uri.EscapeDataString(divisionId)}"
                          + "&selectedStatisticDisplayMode=1"
                          + "&selectedOrgStatRecordingTypeID_ForSort=2520964";

                var result = await _pageFetcher.GetHtmlAsync(url);
                if (!result.IsSuccess)
                {
                    _logger.LogWarning("statLeaders page {Page} for division {DivisionId} returned {Status}",
                        page, divisionId, result.StatusCode);
                    break;
                }

                var pageRows = ParsePage(result.Content);
                if (pageRows.Count == 0) break;

                rows.AddRange(pageRows);
                if (pageRows.Count < PageSize) break;
            }

            var response = new StatLeaders
            {
                DivisionId = divisionId,
                Season = seasonLabel,
                SeasonId = seasonId,
                Rows = rows,
            };

            if (rows.Count > 0)
                _memoryCache.Set(cacheKey, response, DateTimeOffset.Now.Add(_cacheDuration));

            return response;
        }

        /// <summary>
        /// Map a season label ("2026-27") to the numeric id the statLeaders URL
        /// needs, by reading the season dropdown on the division's results page.
        /// A null label returns whichever season the site has selected.
        /// </summary>
        private async Task<(string Id, string Label)> ResolveSeason(string divisionId, string season)
        {
            var url = $"{BaseUrl}/results.html?league={LeagueId}"
                      + $"&selectedDivision={Uri.EscapeDataString(divisionId)}&selectedCompetition=0";

            var result = await _pageFetcher.GetHtmlAsync(url);
            if (!result.IsSuccess)
            {
                _logger.LogWarning("season dropdown page for division {DivisionId} returned {Status}",
                    divisionId, result.StatusCode);
                return (null, null);
            }

            var document = new HtmlDocument();
            document.LoadHtml(result.Content);

            var select = document.DocumentNode.SelectSingleNode("//select[@name='selectedSeason']");
            if (select == null) return (null, null);

            var options = select.SelectNodes(".//option");
            if (options == null) return (null, null);

            if (!string.IsNullOrWhiteSpace(season))
            {
                var match = options.FirstOrDefault(o =>
                    Helpers.NormalizeText(o.InnerText).Equals(season.Trim(), StringComparison.OrdinalIgnoreCase));
                if (match != null)
                    return (match.GetAttributeValue("value", string.Empty), Helpers.NormalizeText(match.InnerText));
            }

            var selected = options.FirstOrDefault(o => o.Attributes.Contains("selected")) ?? options.First();
            return (selected.GetAttributeValue("value", string.Empty), Helpers.NormalizeText(selected.InnerText));
        }

        /// <summary>
        /// Parse one statLeaders page. Column order matches the site's fixed
        /// statistic columns; values are taken positionally and the named
        /// accessors on StatLeader pick apps/goals/assists out of that list.
        /// </summary>
        private static List<StatLeader> ParsePage(string html)
        {
            var rows = new List<StatLeader>();
            if (string.IsNullOrEmpty(html)) return rows;

            var document = new HtmlDocument();
            document.LoadHtml(html);

            var bodyRows = document.DocumentNode.SelectNodes("//tbody/tr");
            if (bodyRows == null) return rows;

            foreach (var tr in bodyRows)
            {
                var link = tr.SelectSingleNode(".//a[contains(@href,'statsForPlayer.html')]");
                var personMatch = link == null
                    ? null
                    : Regex.Match(link.GetAttributeValue("href", string.Empty), @"personID=(\d+)");

                // The player name is the text of the statsForPlayer link; the
                // fixed-col header can be the row's rank cell instead.
                var name = Helpers.NormalizeText(link?.InnerText ?? string.Empty);
                if (string.IsNullOrEmpty(name))
                {
                    var nameNode = tr.SelectSingleNode(".//th[contains(@class,'fixed-col')]");
                    name = Helpers.NormalizeText(nameNode?.InnerText ?? string.Empty);
                }
                if (string.IsNullOrEmpty(name)) continue;

                var teamNode = tr.SelectSingleNode(".//th[contains(@class,'mobile-scroll-col')]");
                string team = string.Empty;
                if (teamNode != null)
                {
                    foreach (var div in teamNode.SelectNodes(".//div") ?? new HtmlNodeCollection(null))
                    {
                        var text = Helpers.NormalizeText(div.InnerText);
                        if (!string.IsNullOrEmpty(text)) team = text;
                    }
                }

                var values = new List<int>();
                foreach (var td in tr.SelectNodes("./td") ?? new HtmlNodeCollection(null))
                {
                    var text = Helpers.NormalizeText(td.InnerText);
                    values.Add(int.TryParse(text, out var value) ? value : 0);
                }

                rows.Add(new StatLeader
                {
                    PersonId = personMatch?.Success == true ? personMatch.Groups[1].Value : null,
                    Name = name,
                    Team = team,
                    Values = values,
                });
            }

            return rows;
        }
    }
}
