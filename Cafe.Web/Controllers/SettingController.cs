using System;
using System.Threading.Tasks;
using Cafe.Model.Model;
using Cafe.Repository.Abstarct;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cafe.Web.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("api/[controller]")]
    [Route("api/settings")]
    [ApiController]
    public class SettingController : ControllerBase
    {
        private readonly ISettingRepository _settingRepository;

        public SettingController(ISettingRepository settingRepository)
        {
            _settingRepository = settingRepository;
        }

        /// <summary>
        /// Retrieves the global cafe settings (General, Hours, Financials, Notifications, Security).
        /// Routes: GET /api/setting, GET /api/settings
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        [ProducesResponseType(typeof(CafeSettingsDto), 200)]
        public async Task<IActionResult> GetSettings()
        {
            try
            {
                var settings = await _settingRepository.GetSettingsAsync();
                bool isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole("Admin");
                if (!isAdmin)
                {
                    settings.Notifications = null!;
                    settings.Security = null!;
                }
                return Ok(settings);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to retrieve cafe settings." });
            }
        }

        /// <summary>
        /// Updates the global cafe settings.
        /// Routes: PUT /api/setting, PUT /api/settings, POST /api/settings
        /// </summary>
        [HttpPut]
        [HttpPost]
        [ProducesResponseType(typeof(CafeSettingsDto), 200)]
        [ProducesResponseType(400)]
        public async Task<IActionResult> UpdateSettings([FromBody] CafeSettingsDto dto)
        {
            if (dto == null)
            {
                return BadRequest(new { message = "Settings data cannot be empty." });
            }

            try
            {
                var updated = await _settingRepository.UpdateSettingsAsync(dto);
                return Ok(updated);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to update cafe settings." });
            }
        }
    }
}
