using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Cafe.Model.Model;
using Cafe.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cafe.Web.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ThemeController : ControllerBase
    {
        private readonly ThemeService _themeService;
        private readonly ThemeBroadcastHub _hub;

        private static readonly JsonSerializerOptions CamelJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public ThemeController(ThemeService themeService, ThemeBroadcastHub hub)
        {
            _themeService = themeService;
            _hub = hub;
        }

        /// <summary>
        /// Returns the currently active global application theme (cached).
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        [ProducesResponseType(typeof(AppThemeDto), 200)]
        public async Task<IActionResult> GetActiveTheme()
        {
            var theme = await _themeService.GetActiveThemeAsync();
            return Ok(theme);
        }

        /// <summary>
        /// Returns all stored theme presets.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("presets")]
        [ProducesResponseType(typeof(List<AppThemeDto>), 200)]
        public async Task<IActionResult> GetPresets()
        {
            var presets = await _themeService.GetPresetsAsync();
            return Ok(presets);
        }

        /// <summary>
        /// Updates and activates the global application theme (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPut]
        [ProducesResponseType(typeof(AppThemeDto), 200)]
        [ProducesResponseType(400)]
        public async Task<IActionResult> UpdateTheme([FromBody] UpdateAppThemeDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var updated = await _themeService.UpdateActiveThemeAsync(request);
                return Ok(updated);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to update global theme." });
            }
        }

        /// <summary>
        /// Activates a saved preset theme by ID (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPost("activate/{id:int}")]
        [ProducesResponseType(typeof(AppThemeDto), 200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> ActivateTheme(int id)
        {
            try
            {
                var activated = await _themeService.ActivateThemeByIdAsync(id);
                return Ok(activated);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to activate theme." });
            }
        }

        /// <summary>
        /// Resets the global theme to the default Classic theme (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPost("reset")]
        [ProducesResponseType(typeof(AppThemeDto), 200)]
        public async Task<IActionResult> ResetTheme()
        {
            try
            {
                var reset = await _themeService.ResetToDefaultAsync();
                return Ok(reset);
            }
            catch (Exception)
            {
                return StatusCode(500, new { message = "Failed to reset global theme." });
            }
        }

        /// <summary>
        /// Server-Sent Events (SSE) stream for real-time global theme synchronization across all active user sessions.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("stream")]
        public async Task StreamThemeUpdates(CancellationToken cancellationToken)
        {
            Response.Headers["Content-Type"] = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["Connection"] = "keep-alive";
            Response.Headers["X-Accel-Buffering"] = "no";

            var (clientId, reader) = _hub.Subscribe();
            try
            {
                // Send current active theme immediately on connect
                var initial = await _themeService.GetActiveThemeAsync();
                var initialJson = JsonSerializer.Serialize(initial, CamelJson);
                await Response.WriteAsync($"event: theme\ndata: {initialJson}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);

                while (!cancellationToken.IsCancellationRequested)
                {
                    using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    heartbeatCts.CancelAfter(TimeSpan.FromSeconds(25));

                    try
                    {
                        var nextTheme = await reader.ReadAsync(heartbeatCts.Token);
                        var json = JsonSerializer.Serialize(nextTheme, CamelJson);
                        await Response.WriteAsync($"event: theme\ndata: {json}\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        // Keep-alive comment so proxies (Render/Cloudflare/Vercel) do not drop idle SSE connections
                        await Response.WriteAsync(": keepalive\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Client disconnected normally
            }
            finally
            {
                _hub.Unsubscribe(clientId);
            }
        }
    }
}
