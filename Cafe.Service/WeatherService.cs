using System;
using System.Threading.Tasks;
using Cafe.Data;
using Cafe.Model.Model;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Service
{
    public class WeatherService
    {
        private readonly ApplicationDbContext _dbContext;

        public WeatherService(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        /// <summary>
        /// Returns the single current weather row from the database, creating an initial row only once if empty.
        /// </summary>
        public async Task<WeatherDto> GetCurrentWeatherAsync()
        {
            var entity = await _dbContext.Weathers.FirstOrDefaultAsync();
            if (entity == null)
            {
                entity = CreateInitialEntity();
                await _dbContext.Weathers.AddAsync(entity);
                await _dbContext.SaveChangesAsync();
            }

            return MapToDto(entity);
        }

        /// <summary>
        /// Updates the single current weather row in the database (inserts once if none exists).
        /// </summary>
        public async Task<WeatherDto> UpdateWeatherAsync(UpdateWeatherDto dto)
        {
            var entity = await _dbContext.Weathers.FirstOrDefaultAsync();
            if (entity == null)
            {
                entity = CreateInitialEntity();
                await _dbContext.Weathers.AddAsync(entity);
            }

            if (!string.IsNullOrWhiteSpace(dto.Location))
            {
                entity.Location = dto.Location.Trim();
            }

            entity.TemperatureC = dto.TemperatureC;
            entity.Condition = dto.Condition.Trim();
            entity.Humidity = dto.Humidity;
            entity.WindSpeedKmh = dto.WindSpeedKmh;
            entity.Icon = string.IsNullOrWhiteSpace(dto.Icon) ? entity.Icon : dto.Icon.Trim();
            entity.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            return MapToDto(entity);
        }

        public static Weather CreateInitialEntity() => new()
        {
            Location = "Little Talk Cafe",
            TemperatureC = 24.0m,
            Condition = "Clear",
            Humidity = 50,
            WindSpeedKmh = 8.0m,
            Icon = "☀️",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        private static WeatherDto MapToDto(Weather entity) => new()
        {
            Id = entity.Id,
            Location = entity.Location,
            TemperatureC = entity.TemperatureC,
            Condition = entity.Condition,
            Humidity = entity.Humidity,
            WindSpeedKmh = entity.WindSpeedKmh,
            Icon = entity.Icon,
            UpdatedAt = entity.UpdatedAt
        };
    }
}
