using FullTimeAPI.Models;

namespace FullTimeAPI.Services.Interfaces
{
    public interface IFixtureStatsService
    {

        /// <summary>
        /// The per-match Additional Stats table: goals, assists, cards and
        /// substitutions with the minute they happened, per player.
        /// </summary>
        Task<List<FixtureStat>> GetFixtureStats(string fixtureId);
    }
}
