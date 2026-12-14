using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Channels;
using System.Threading.Tasks;
using Cafe.Data;
using Cafe.Model.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Cafe.Service
{
    public class ThemeBroadcastHub
    {
        private readonly ConcurrentDictionary<Guid, Channel<AppThemeDto>> _clients = new();

        public (Guid ClientId, ChannelReader<AppThemeDto> Reader) Subscribe()
        {
            var id = Guid.NewGuid();
            var channel = Channel.CreateBounded<AppThemeDto>(new BoundedChannelOptions(10)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });
            _clients[id] = channel;
            return (id, channel.Reader);
        }

        public void Unsubscribe(Guid clientId)
        {
            if (_clients.TryRemove(clientId, out var channel))
            {
                channel.Writer.TryComplete();
            }
        }

        public void Broadcast(AppThemeDto theme)
        {
            foreach (var client in _clients.Values)
            {
                client.Writer.TryWrite(theme);
            }
        }
    }

    public class ThemeService
    {
        private const string ActiveThemeCacheKey = "global_active_app_theme";
        private readonly ApplicationDbContext _dbContext;
        private readonly IMemoryCache _cache;
        private readonly ThemeBroadcastHub _hub;
        private readonly ILogger<ThemeService> _logger;

        public ThemeService(
            ApplicationDbContext dbContext,
            IMemoryCache cache,
            ThemeBroadcastHub hub,
            ILogger<ThemeService> logger)
        {
            _dbContext = dbContext;
            _cache = cache;
            _hub = hub;
            _logger = logger;
        }

        public async Task<AppThemeDto> GetActiveThemeAsync()
        {
            if (_cache.TryGetValue(ActiveThemeCacheKey, out AppThemeDto? cached) && cached != null)
            {
                return cached;
            }

            try
            {
                var entity = await _dbContext.AppThemes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.IsActive);

                if (entity == null)
                {
                    entity = await _dbContext.AppThemes
                        .AsNoTracking()
                        .OrderBy(t => t.Id)
                        .FirstOrDefaultAsync();
                }

                var dto = entity != null ? MapToDto(entity) : GetDefaultThemeDto();
                _cache.Set(ActiveThemeCacheKey, dto, TimeSpan.FromMinutes(10));
                return dto;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load active theme from database; returning safe default.");
                return GetDefaultThemeDto();
            }
        }

        public async Task<List<AppThemeDto>> GetPresetsAsync()
        {
            var themes = await _dbContext.AppThemes
                .AsNoTracking()
                .OrderBy(t => t.Id)
                .ToListAsync();

            return themes.Select(MapToDto).ToList();
        }

        public async Task<AppThemeDto> UpdateActiveThemeAsync(UpdateAppThemeDto dto)
        {
            using var tx = await _dbContext.Database.BeginTransactionAsync();

            var activeList = await _dbContext.AppThemes.Where(t => t.IsActive).ToListAsync();
            foreach (var item in activeList)
            {
                item.IsActive = false;
            }

            var target = await _dbContext.AppThemes
                .FirstOrDefaultAsync(t => t.PresetId == dto.PresetId);

            if (target == null || dto.PresetId == "custom")
            {
                target = activeList.FirstOrDefault(t => t.PresetId == "custom");
                if (target == null)
                {
                    target = new AppTheme { CreatedAt = DateTime.UtcNow };
                    await _dbContext.AppThemes.AddAsync(target);
                }
            }

            target.ThemeName = dto.ThemeName.Trim();
            target.PresetId = dto.PresetId.Trim().ToLowerInvariant();
            target.PrimaryColor = dto.PrimaryColor.Trim();
            target.SecondaryColor = dto.SecondaryColor.Trim();
            target.BackgroundColor = dto.BackgroundColor.Trim();
            target.SurfaceColor = dto.SurfaceColor.Trim();
            target.TextPrimary = dto.TextPrimary.Trim();
            target.TextSecondary = dto.TextSecondary.Trim();
            target.BorderColor = string.IsNullOrWhiteSpace(dto.BorderColor) ? "#E5E0D5" : dto.BorderColor.Trim();
            target.ButtonBackground = string.IsNullOrWhiteSpace(dto.ButtonBackground) ? dto.PrimaryColor.Trim() : dto.ButtonBackground.Trim();
            target.ButtonText = dto.ButtonText.Trim();
            target.SidebarBackground = string.IsNullOrWhiteSpace(dto.SidebarBackground) ? dto.NavbarBackground.Trim() : dto.SidebarBackground.Trim();
            target.SidebarText = string.IsNullOrWhiteSpace(dto.SidebarText) ? dto.NavbarText.Trim() : dto.SidebarText.Trim();
            target.NavbarBackground = dto.NavbarBackground.Trim();
            target.NavbarText = dto.NavbarText.Trim();
            target.CardBackground = string.IsNullOrWhiteSpace(dto.CardBackground) ? dto.SurfaceColor.Trim() : dto.CardBackground.Trim();
            target.InputBackground = string.IsNullOrWhiteSpace(dto.InputBackground) ? dto.SurfaceColor.Trim() : dto.InputBackground.Trim();
            target.SuccessColor = string.IsNullOrWhiteSpace(dto.SuccessColor) ? "#16A34A" : dto.SuccessColor.Trim();
            target.WarningColor = string.IsNullOrWhiteSpace(dto.WarningColor) ? "#D97706" : dto.WarningColor.Trim();
            target.ErrorColor = string.IsNullOrWhiteSpace(dto.ErrorColor) ? "#DC2626" : dto.ErrorColor.Trim();
            target.HeroTextColor = string.IsNullOrWhiteSpace(dto.HeroTextColor) ? dto.TextPrimary.Trim() : dto.HeroTextColor.Trim();
            target.HeroTaglineColor = string.IsNullOrWhiteSpace(dto.HeroTaglineColor) ? dto.TextSecondary.Trim() : dto.HeroTaglineColor.Trim();
            target.IsActive = true;
            target.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            await SyncToSettingsTableAsync(target);
            await tx.CommitAsync();

            var result = MapToDto(target);
            InvalidateAndBroadcast(result);
            return result;
        }

        public async Task<AppThemeDto> ActivateThemeByIdAsync(int id)
        {
            using var tx = await _dbContext.Database.BeginTransactionAsync();

            var target = await _dbContext.AppThemes.FirstOrDefaultAsync(t => t.Id == id);
            if (target == null)
            {
                throw new KeyNotFoundException($"Theme with ID {id} not found.");
            }

            var all = await _dbContext.AppThemes.Where(t => t.IsActive && t.Id != id).ToListAsync();
            foreach (var item in all)
            {
                item.IsActive = false;
            }

            target.IsActive = true;
            target.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            await SyncToSettingsTableAsync(target);
            await tx.CommitAsync();

            var result = MapToDto(target);
            InvalidateAndBroadcast(result);
            return result;
        }

        public async Task<AppThemeDto> ResetToDefaultAsync()
        {
            using var tx = await _dbContext.Database.BeginTransactionAsync();

            var active = await _dbContext.AppThemes.Where(t => t.IsActive).ToListAsync();
            foreach (var item in active)
            {
                item.IsActive = false;
            }

            var classic = await _dbContext.AppThemes.FirstOrDefaultAsync(t => t.PresetId == "classic");
            if (classic == null)
            {
                classic = CreateDefaultEntity();
                await _dbContext.AppThemes.AddAsync(classic);
            }

            classic.IsActive = true;
            classic.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            await SyncToSettingsTableAsync(classic);
            await tx.CommitAsync();

            var result = MapToDto(classic);
            InvalidateAndBroadcast(result);
            return result;
        }

        public async Task SyncFromCustomerThemeDtoAsync(CustomerThemeDto dto)
        {
            if (dto == null) return;

            var update = new UpdateAppThemeDto
            {
                ThemeName = string.IsNullOrWhiteSpace(dto.PresetId) ? "Custom Theme" : dto.PresetId,
                PresetId = string.IsNullOrWhiteSpace(dto.PresetId) ? "custom" : dto.PresetId,
                PrimaryColor = dto.PrimaryColor,
                SecondaryColor = dto.AccentColor,
                BackgroundColor = dto.BackgroundColor,
                SurfaceColor = dto.CardBgColor,
                CardBackground = dto.CardBgColor,
                InputBackground = dto.CardBgColor,
                TextPrimary = dto.TextColor,
                TextSecondary = dto.MutedTextColor,
                ButtonBackground = dto.PrimaryColor,
                ButtonText = dto.ButtonTextColor,
                NavbarBackground = dto.HeaderBgColor,
                NavbarText = dto.HeaderTextColor,
                SidebarBackground = dto.HeaderBgColor,
                SidebarText = dto.HeaderTextColor,
                HeroTextColor = dto.HeroTextColor ?? dto.TextColor,
                HeroTaglineColor = dto.HeroTaglineColor ?? dto.MutedTextColor
            };

            await UpdateActiveThemeAsync(update);
        }

        private async Task SyncToSettingsTableAsync(AppTheme theme)
        {
            var settings = await _dbContext.Settings.FirstOrDefaultAsync();
            if (settings == null) return;

            var customerTheme = new CustomerThemeDto
            {
                PresetId = theme.PresetId,
                BackgroundColor = theme.BackgroundColor,
                CardBgColor = theme.CardBackground,
                TextColor = theme.TextPrimary,
                MutedTextColor = theme.TextSecondary,
                PrimaryColor = theme.PrimaryColor,
                ButtonTextColor = theme.ButtonText,
                AccentColor = theme.SecondaryColor,
                HeaderBgColor = theme.NavbarBackground,
                HeaderTextColor = theme.NavbarText,
                HeroTextColor = theme.HeroTextColor,
                HeroTaglineColor = theme.HeroTaglineColor
            };

            settings.CustomerThemeJson = JsonSerializer.Serialize(customerTheme, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            settings.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
        }

        private void InvalidateAndBroadcast(AppThemeDto dto)
        {
            _cache.Set(ActiveThemeCacheKey, dto, TimeSpan.FromMinutes(10));
            _hub.Broadcast(dto);
        }

        public static AppThemeDto MapToDto(AppTheme entity) => new()
        {
            Id = entity.Id,
            ThemeName = entity.ThemeName,
            PresetId = entity.PresetId,
            PrimaryColor = entity.PrimaryColor,
            SecondaryColor = entity.SecondaryColor,
            BackgroundColor = entity.BackgroundColor,
            SurfaceColor = entity.SurfaceColor,
            TextPrimary = entity.TextPrimary,
            TextSecondary = entity.TextSecondary,
            BorderColor = entity.BorderColor,
            ButtonBackground = entity.ButtonBackground,
            ButtonText = entity.ButtonText,
            SidebarBackground = entity.SidebarBackground,
            SidebarText = entity.SidebarText,
            NavbarBackground = entity.NavbarBackground,
            NavbarText = entity.NavbarText,
            CardBackground = entity.CardBackground,
            InputBackground = entity.InputBackground,
            SuccessColor = entity.SuccessColor,
            WarningColor = entity.WarningColor,
            ErrorColor = entity.ErrorColor,
            HeroTextColor = entity.HeroTextColor,
            HeroTaglineColor = entity.HeroTaglineColor,
            IsActive = entity.IsActive,
            UpdatedAt = entity.UpdatedAt
        };

        public static AppThemeDto GetDefaultThemeDto() => MapToDto(CreateDefaultEntity());

        public static AppTheme CreateDefaultEntity() => new()
        {
            ThemeName = "Classic Warm Cafe",
            PresetId = "classic",
            PrimaryColor = "#525F47",
            SecondaryColor = "#8AA38B",
            BackgroundColor = "#C9B88C",
            SurfaceColor = "#FFFFFF",
            TextPrimary = "#3A2F24",
            TextSecondary = "#78716C",
            BorderColor = "#E5E0D5",
            ButtonBackground = "#525F47",
            ButtonText = "#FFFFFF",
            SidebarBackground = "#FFFFFF",
            SidebarText = "#4E220F",
            NavbarBackground = "#FFFFFF",
            NavbarText = "#4E220F",
            CardBackground = "#FFFFFF",
            InputBackground = "#FFFFFF",
            SuccessColor = "#16A34A",
            WarningColor = "#D97706",
            ErrorColor = "#DC2626",
            HeroTextColor = "#3B2416",
            HeroTaglineColor = "#6F4E37",
            IsActive = true
        };
    }
}
