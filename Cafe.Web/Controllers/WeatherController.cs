using System;
using System.Threading.Tasks;
using Cafe.Model.Model;
using Cafe.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Cafe.Web.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class WeatherController : ControllerBase
    {
        private readonly WeatherService _weatherService;
        private readonly ILogger<WeatherController> _logger;

        public WeatherController(WeatherService weatherService, ILogger<WeatherController> logger)
        {
            _weatherService = weatherService;
            _logger = logger;
        }

        /// <summary>
        /// Gets the single current weather record from the database.
        /// Route: GET /api/weather
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        [ProducesResponseType(typeof(WeatherDto), 200)]
        public async Task<IActionResult> GetCurrentWeather()
        {
            try
            {
                var weather = await _weatherService.GetCurrentWeatherAsync();
                return Ok(weather);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve weather");
                return StatusCode(500, new { message = "Failed to retrieve current weather." });
            }
        }

        /// <summary>
        /// Updates the single current weather record in the database.
        /// Routes: PUT /api/weather, POST /api/weather
        /// </summary>
        [AllowAnonymous]
        [HttpPut]
        [HttpPost]
        [ProducesResponseType(typeof(WeatherDto), 200)]
        [ProducesResponseType(400)]
        public async Task<IActionResult> UpdateWeather([FromBody] UpdateWeatherDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var updated = await _weatherService.UpdateWeatherAsync(request);
                return Ok(updated);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update weather");
                return StatusCode(500, new { message = "Failed to update current weather." });
            }
        }
    }
}
