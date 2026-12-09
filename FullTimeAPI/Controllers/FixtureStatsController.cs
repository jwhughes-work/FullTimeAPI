using FullTimeAPI.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace FullTimeAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FixtureStatsController : ControllerBase
    {
        private readonly IFixtureStatsService _fixtureStatsService;

        public FixtureStatsController(IFixtureStatsService fixtureStatsService)
        {
            _fixtureStatsService = fixtureStatsService;
        }


        /// <summary>
        /// Per-match stat lines for one fixture: goals, assists, cards and
        /// substitutions with the minute, per player.
        /// </summary>
        [HttpGet("{fixtureId}")]
        public async Task<IActionResult> GetFixtureStats(string fixtureId)
        {
            var stats = await _fixtureStatsService.GetFixtureStats(fixtureId);
            return Ok(stats);
        }
    }
}
