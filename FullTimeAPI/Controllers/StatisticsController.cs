using FullTimeAPI.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace FullTimeAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StatisticsController : ControllerBase
    {
        private readonly IStatisticsService _statisticsService;

        public StatisticsController(IStatisticsService statisticsService)
        {
            _statisticsService = statisticsService;
        }

        /// <summary>
        /// Season stat leaders for a division: apps, goals, assists, cards,
        /// minutes per player, with the FullTime person id for stable matching.
        /// </summary>
        /// <param name="divisionId">FullTime division id, e.g. 175685803.</param>
        /// <param name="season">Season label, e.g. 2026-27. Omit for the current season.</param>
        [HttpGet("{divisionId}")]
        public async Task<IActionResult> GetStatLeaders(string divisionId, [FromQuery] string season = null)
        {
            var leaders = await _statisticsService.GetStatLeaders(divisionId, season);
            return Ok(leaders);
        }
    }
}
