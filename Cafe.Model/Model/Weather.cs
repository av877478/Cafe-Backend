using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cafe.Model.Model
{
    [Table("weather")]
    public class Weather
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        [Column("location")]
        public string Location { get; set; } = "Little Talk Cafe";

        [Column("temperature_c")]
        public decimal TemperatureC { get; set; } = 24.0m;

        [Required]
        [MaxLength(50)]
        [Column("condition")]
        public string Condition { get; set; } = "Clear";

        [Column("humidity")]
        public int Humidity { get; set; } = 50;

        [Column("wind_speed_kmh")]
        public decimal WindSpeedKmh { get; set; } = 8.0m;

        [MaxLength(20)]
        [Column("icon")]
        public string Icon { get; set; } = "☀️";

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public class WeatherDto
    {
        public int Id { get; set; }
        public string Location { get; set; } = "Little Talk Cafe";
        public decimal TemperatureC { get; set; }
        public string Condition { get; set; } = "Clear";
        public int Humidity { get; set; }
        public decimal WindSpeedKmh { get; set; }
        public string Icon { get; set; } = "☀️";
        public DateTime UpdatedAt { get; set; }
    }

    public class UpdateWeatherDto
    {
        [MaxLength(100)]
        public string? Location { get; set; }

        [Range(-60, 70)]
        public decimal TemperatureC { get; set; }

        [Required, MaxLength(50)]
        public string Condition { get; set; } = "Clear";

        [Range(0, 100)]
        public int Humidity { get; set; }

        [Range(0, 400)]
        public decimal WindSpeedKmh { get; set; }

        [MaxLength(20)]
        public string? Icon { get; set; }
    }
}
