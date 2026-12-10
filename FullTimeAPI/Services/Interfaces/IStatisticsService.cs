using FullTimeAPI.Models;

namespace FullTimeAPI.Services.Interfaces
{
    public interface IStatisticsService
    {
        /// <summary>
        /// Season stat leaders for one division (apps, goals, assists, cards,
        /// minutes...). <paramref name="season"/> is a label such as
        /// "2026-27"; null means the season the site currently shows.
        /// </summary>
        Task<StatLeaders> GetStatLeaders(string divisionId, string season);
    }
}
