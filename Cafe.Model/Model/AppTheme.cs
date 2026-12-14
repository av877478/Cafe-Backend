using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cafe.Model.Model
{
    [Table("app_theme")]
    public class AppTheme
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        [Column("theme_name")]
        public string ThemeName { get; set; } = "Classic Warm Cafe";

        [Required]
        [MaxLength(50)]
        [Column("preset_id")]
        public string PresetId { get; set; } = "classic";

        [Required]
        [MaxLength(20)]
        [Column("primary_color")]
        public string PrimaryColor { get; set; } = "#525F47";

        [Required]
        [MaxLength(20)]
        [Column("secondary_color")]
        public string SecondaryColor { get; set; } = "#8AA38B";

        [Required]
        [MaxLength(20)]
        [Column("background_color")]
        public string BackgroundColor { get; set; } = "#C9B88C";

        [Required]
        [MaxLength(20)]
        [Column("surface_color")]
        public string SurfaceColor { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("text_primary")]
        public string TextPrimary { get; set; } = "#3A2F24";

        [Required]
        [MaxLength(20)]
        [Column("text_secondary")]
        public string TextSecondary { get; set; } = "#78716C";

        [Required]
        [MaxLength(20)]
        [Column("border_color")]
        public string BorderColor { get; set; } = "#E5E0D5";

        [Required]
        [MaxLength(20)]
        [Column("button_background")]
        public string ButtonBackground { get; set; } = "#525F47";

        [Required]
        [MaxLength(20)]
        [Column("button_text")]
        public string ButtonText { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("sidebar_background")]
        public string SidebarBackground { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("sidebar_text")]
        public string SidebarText { get; set; } = "#4E220F";

        [Required]
        [MaxLength(20)]
        [Column("navbar_background")]
        public string NavbarBackground { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("navbar_text")]
        public string NavbarText { get; set; } = "#4E220F";

        [Required]
        [MaxLength(20)]
        [Column("card_background")]
        public string CardBackground { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("input_background")]
        public string InputBackground { get; set; } = "#FFFFFF";

        [Required]
        [MaxLength(20)]
        [Column("success_color")]
        public string SuccessColor { get; set; } = "#16A34A";

        [Required]
        [MaxLength(20)]
        [Column("warning_color")]
        public string WarningColor { get; set; } = "#D97706";

        [Required]
        [MaxLength(20)]
        [Column("error_color")]
        public string ErrorColor { get; set; } = "#DC2626";

        [MaxLength(20)]
        [Column("hero_text_color")]
        public string HeroTextColor { get; set; } = "#3B2416";

        [MaxLength(20)]
        [Column("hero_tagline_color")]
        public string HeroTaglineColor { get; set; } = "#6F4E37";

        [Column("is_active")]
        public bool IsActive { get; set; } = false;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public class AppThemeDto
    {
        public int Id { get; set; }
        public string ThemeName { get; set; } = "Classic Warm Cafe";
        public string PresetId { get; set; } = "classic";
        public string PrimaryColor { get; set; } = "#525F47";
        public string SecondaryColor { get; set; } = "#8AA38B";
        public string BackgroundColor { get; set; } = "#C9B88C";
        public string SurfaceColor { get; set; } = "#FFFFFF";
        public string TextPrimary { get; set; } = "#3A2F24";
        public string TextSecondary { get; set; } = "#78716C";
        public string BorderColor { get; set; } = "#E5E0D5";
        public string ButtonBackground { get; set; } = "#525F47";
        public string ButtonText { get; set; } = "#FFFFFF";
        public string SidebarBackground { get; set; } = "#FFFFFF";
        public string SidebarText { get; set; } = "#4E220F";
        public string NavbarBackground { get; set; } = "#FFFFFF";
        public string NavbarText { get; set; } = "#4E220F";
        public string CardBackground { get; set; } = "#FFFFFF";
        public string InputBackground { get; set; } = "#FFFFFF";
        public string SuccessColor { get; set; } = "#16A34A";
        public string WarningColor { get; set; } = "#D97706";
        public string ErrorColor { get; set; } = "#DC2626";
        public string HeroTextColor { get; set; } = "#3B2416";
        public string HeroTaglineColor { get; set; } = "#6F4E37";
        public bool IsActive { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class UpdateAppThemeDto
    {
        private const string HexPattern = @"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$";

        [Required, MaxLength(100)]
        public string ThemeName { get; set; } = "Custom Theme";

        [Required, MaxLength(50)]
        public string PresetId { get; set; } = "custom";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for PrimaryColor.")]
        public string PrimaryColor { get; set; } = "#525F47";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for SecondaryColor.")]
        public string SecondaryColor { get; set; } = "#8AA38B";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for BackgroundColor.")]
        public string BackgroundColor { get; set; } = "#C9B88C";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for SurfaceColor.")]
        public string SurfaceColor { get; set; } = "#FFFFFF";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for TextPrimary.")]
        public string TextPrimary { get; set; } = "#3A2F24";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for TextSecondary.")]
        public string TextSecondary { get; set; } = "#78716C";

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for BorderColor.")]
        public string? BorderColor { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for ButtonBackground.")]
        public string? ButtonBackground { get; set; }

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for ButtonText.")]
        public string ButtonText { get; set; } = "#FFFFFF";

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for SidebarBackground.")]
        public string? SidebarBackground { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for SidebarText.")]
        public string? SidebarText { get; set; }

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for NavbarBackground.")]
        public string NavbarBackground { get; set; } = "#FFFFFF";

        [Required, RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for NavbarText.")]
        public string NavbarText { get; set; } = "#4E220F";

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for CardBackground.")]
        public string? CardBackground { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for InputBackground.")]
        public string? InputBackground { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for SuccessColor.")]
        public string? SuccessColor { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for WarningColor.")]
        public string? WarningColor { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for ErrorColor.")]
        public string? ErrorColor { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for HeroTextColor.")]
        public string? HeroTextColor { get; set; }

        [RegularExpression(HexPattern, ErrorMessage = "Invalid hex color for HeroTaglineColor.")]
        public string? HeroTaglineColor { get; set; }
    }
}
