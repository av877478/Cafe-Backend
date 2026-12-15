using System.Text;
using System.Threading.RateLimiting;
using Cafe.Data;
using Cafe.Repository.Abstarct;
using Cafe.Repository.Concreate;
using Cafe.Service;
using Cafe.Web.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// 1. Controllers
// --------------------------------------------------
builder.Services.AddControllers(options =>
{
    options.ModelBinderProviders.Insert(0, new EncryptedIntModelBinderProvider());
});

// --------------------------------------------------
// 2. Database Context (PostgreSQL / Supabase)
// --------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(connectionString);
});

// --------------------------------------------------
// 3. Dependency Injection (Pattern: Controller -> IRepository -> Repository -> Service)
// --------------------------------------------------
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<IAccountRepository, AccountRepository>();

builder.Services.AddScoped<TableService>();
builder.Services.AddScoped<ITableRepository, TableRepository>();

builder.Services.AddScoped<QrCodeService>();
builder.Services.AddScoped<IQrCodeRepository, QrCodeRepository>();

builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();

builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();

builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
builder.Services.AddScoped<ProductVisualizationService>();
builder.Services.AddScoped<IProductVisualizationRepository, ProductVisualizationRepository>();

builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();

builder.Services.AddScoped<KitchenService>();
builder.Services.AddScoped<IKitchenRepository, KitchenRepository>();

builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<IStaffRepository, StaffRepository>();

builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ThemeBroadcastHub>();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<WeatherService>();

builder.Services.AddScoped<SettingService>();
builder.Services.AddScoped<ISettingRepository, SettingRepository>();

builder.Services.AddScoped<CustomerHomeService>();
builder.Services.AddScoped<ICustomerHomeRepository, CustomerHomeRepository>();

builder.Services.AddScoped<CustomerMenuService>();
builder.Services.AddScoped<ICustomerMenuRepository, CustomerMenuRepository>();

builder.Services.AddScoped<CustomerCartService>();
builder.Services.AddScoped<ICustomerCartRepository, CustomerCartRepository>();

builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();

// --------------------------------------------------
// 4. CORS Policy (Explicit Allowlist)
// --------------------------------------------------
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
var frontendBaseUrl = builder.Configuration["Frontend:BaseUrl"];
var allowedOrigins = new HashSet<string>(configuredOrigins, StringComparer.OrdinalIgnoreCase)
{
    "http://localhost:4200",
    "https://localhost:4200"
};
if (!string.IsNullOrWhiteSpace(frontendBaseUrl))
{
    allowedOrigins.Add(frontendBaseUrl.TrimEnd('/'));
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrWhiteSpace(origin)) return false;
                var normalized = origin.TrimEnd('/');
                if (allowedOrigins.Contains(normalized)) return true;

                if (builder.Environment.IsDevelopment() && Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
                {
                    return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                           uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);
                }

                return false;
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// --------------------------------------------------
// 4b. Rate Limiting (Brute-force & Abuse Protection)
// --------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("checkout", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// --------------------------------------------------
// 5. JWT Authentication & Authorization
// --------------------------------------------------
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) ||
    jwtKey.StartsWith("SET_STRONG_", StringComparison.OrdinalIgnoreCase) ||
    jwtKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key must be configured via environment variables or user secrets and be at least 32 characters long.");
}
var keyBytes = Encoding.UTF8.GetBytes(jwtKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes),

        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "Cafe",

        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "Cafe Api",

        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});

builder.Services.AddAuthorization();

// --------------------------------------------------
// 6. Swagger API Documentation & Testing Configuration
// --------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Little Talk Cafe - API Testing Interface",
        Version = "v1",
        Description = "Interactive Swagger UI for Little Talk Cafe Admin Registration, OTP Verification, and JWT Authentication."
    });

    // Add JWT Bearer Security Definition for Swagger UI "Authorize" Button
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token only (no need to write 'Bearer '). Example: eyJhbGciOi..."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// --------------------------------------------------
// 7. Build Application Pipeline
// --------------------------------------------------
var app = builder.Build();

// Swagger Middleware (Development only)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Security Response Headers
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowFrontend");
app.UseRateLimiter();

// Configure Static Files with 3D model & safe image MIME types (no SVG script execution)
var contentTypeProvider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".glb"] = "model/gltf-binary";
contentTypeProvider.Mappings[".gltf"] = "model/gltf+json";
contentTypeProvider.Mappings[".usdz"] = "model/vnd.usdz+zip";
contentTypeProvider.Mappings[".bin"] = "application/octet-stream";
contentTypeProvider.Mappings[".webp"] = "image/webp";
contentTypeProvider.Mappings[".avif"] = "image/avif";
contentTypeProvider.Mappings[".heic"] = "image/heic";
contentTypeProvider.Mappings[".heif"] = "image/heif";

// Ensure upload folders exist
var uploadsModelsPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "uploads", "models");
var uploadsImagesPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "uploads", "images");
Directory.CreateDirectory(uploadsModelsPath);
Directory.CreateDirectory(uploadsImagesPath);

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider
});

if (app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

// Ensure ProductVisualizations Table Exists
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.ExecuteSqlRaw(@"
            ALTER TABLE ""Users"" ADD COLUMN IF NOT EXISTS ""is_veryfied"" BOOLEAN NOT NULL DEFAULT FALSE;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'Users' AND column_name = 'IsEmailVerified') THEN
                    ALTER TABLE ""Users"" ALTER COLUMN ""IsEmailVerified"" SET DEFAULT FALSE;
                    ALTER TABLE ""Users"" ALTER COLUMN ""IsEmailVerified"" DROP NOT NULL;
                END IF;
            END $$;
        ");
        db.Database.ExecuteSqlRaw(@"
            ALTER TABLE ""Settings"" ADD COLUMN IF NOT EXISTS ""CustomerThemeJson"" TEXT NOT NULL DEFAULT '';
            ALTER TABLE ""Settings"" ADD COLUMN IF NOT EXISTS ""EnableCustomerGame"" BOOLEAN NOT NULL DEFAULT FALSE;
        ");
        db.Database.ExecuteSqlRaw(@"
            CREATE TABLE IF NOT EXISTS ""ProductVisualizations"" (
                ""Id"" SERIAL PRIMARY KEY,
                ""ProductId"" INTEGER NOT NULL UNIQUE,
                ""ProductImageUrl"" VARCHAR(1000) NULL,
                ""Model3DUrl"" VARCHAR(1000) NULL,
                ""UsdzModelUrl"" VARCHAR(1000) NULL,
                ""Is3DEnabled"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""IsAREnabled"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""IsAutoRotateEnabled"" BOOLEAN NOT NULL DEFAULT TRUE,
                ""CreatedAt"" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
                ""UpdatedAt"" TIMESTAMP WITH TIME ZONE NULL,
                CONSTRAINT ""FK_ProductVisualizations_Products_ProductId"" FOREIGN KEY (""ProductId"") REFERENCES ""Products"" (""Id"") ON DELETE CASCADE
            );
        ");
        db.Database.ExecuteSqlRaw(@"
            CREATE TABLE IF NOT EXISTS ""app_theme"" (
                ""id"" SERIAL PRIMARY KEY,
                ""theme_name"" VARCHAR(100) NOT NULL,
                ""preset_id"" VARCHAR(50) NOT NULL,
                ""primary_color"" VARCHAR(20) NOT NULL,
                ""secondary_color"" VARCHAR(20) NOT NULL,
                ""background_color"" VARCHAR(20) NOT NULL,
                ""surface_color"" VARCHAR(20) NOT NULL,
                ""text_primary"" VARCHAR(20) NOT NULL,
                ""text_secondary"" VARCHAR(20) NOT NULL,
                ""border_color"" VARCHAR(20) NOT NULL,
                ""button_background"" VARCHAR(20) NOT NULL,
                ""button_text"" VARCHAR(20) NOT NULL,
                ""sidebar_background"" VARCHAR(20) NOT NULL,
                ""sidebar_text"" VARCHAR(20) NOT NULL,
                ""navbar_background"" VARCHAR(20) NOT NULL,
                ""navbar_text"" VARCHAR(20) NOT NULL,
                ""card_background"" VARCHAR(20) NOT NULL,
                ""input_background"" VARCHAR(20) NOT NULL,
                ""success_color"" VARCHAR(20) NOT NULL DEFAULT '#16A34A',
                ""warning_color"" VARCHAR(20) NOT NULL DEFAULT '#D97706',
                ""error_color"" VARCHAR(20) NOT NULL DEFAULT '#DC2626',
                ""hero_text_color"" VARCHAR(20) NOT NULL DEFAULT '#3B2416',
                ""hero_tagline_color"" VARCHAR(20) NOT NULL DEFAULT '#6F4E37',
                ""is_active"" BOOLEAN NOT NULL DEFAULT FALSE,
                ""created_at"" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
                ""updated_at"" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW()
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ""ux_app_theme_single_active"" ON ""app_theme"" (""is_active"") WHERE ""is_active"" = TRUE;
            ALTER TABLE ""app_theme"" ENABLE ROW LEVEL SECURITY;
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_policies WHERE tablename = 'app_theme' AND policyname = 'Allow public read active app_theme') THEN
                    CREATE POLICY ""Allow public read active app_theme"" ON ""app_theme"" FOR SELECT USING (true);
                END IF;
            END $$;
        ");

        if (!db.AppThemes.Any())
        {
            var presets = new[]
            {
                ThemeService.CreateDefaultEntity(),
                new Cafe.Model.Model.AppTheme
                {
                    ThemeName = "Pink (Rose & Berry)", PresetId = "rose",
                    PrimaryColor = "#BE185D", SecondaryColor = "#F472B6", BackgroundColor = "#FDF2F8",
                    SurfaceColor = "#FFFFFF", TextPrimary = "#500724", TextSecondary = "#9D174D",
                    BorderColor = "#FBCFE8", ButtonBackground = "#BE185D", ButtonText = "#FFFFFF",
                    SidebarBackground = "#FFF5F9", SidebarText = "#831843", NavbarBackground = "#FFF5F9",
                    NavbarText = "#831843", CardBackground = "#FFFFFF", InputBackground = "#FFFFFF",
                    HeroTextColor = "#831843", HeroTaglineColor = "#BE185D", IsActive = false
                },
                new Cafe.Model.Model.AppTheme
                {
                    ThemeName = "Blue (Ocean Breeze)", PresetId = "ocean",
                    PrimaryColor = "#0284C7", SecondaryColor = "#38BDF8", BackgroundColor = "#EBF5FF",
                    SurfaceColor = "#FFFFFF", TextPrimary = "#0F172A", TextSecondary = "#475569",
                    BorderColor = "#BAE6FD", ButtonBackground = "#0284C7", ButtonText = "#FFFFFF",
                    SidebarBackground = "#F8FBFF", SidebarText = "#0369A1", NavbarBackground = "#F8FBFF",
                    NavbarText = "#0369A1", CardBackground = "#FFFFFF", InputBackground = "#FFFFFF",
                    HeroTextColor = "#0C4A6E", HeroTaglineColor = "#0284C7", IsActive = false
                },
                new Cafe.Model.Model.AppTheme
                {
                    ThemeName = "Green (Matcha & Sage)", PresetId = "matcha",
                    PrimaryColor = "#2D6A4F", SecondaryColor = "#74C69D", BackgroundColor = "#E8F3EA",
                    SurfaceColor = "#FFFFFF", TextPrimary = "#1B4332", TextSecondary = "#52796F",
                    BorderColor = "#B7E4C7", ButtonBackground = "#2D6A4F", ButtonText = "#FFFFFF",
                    SidebarBackground = "#F4FAF5", SidebarText = "#1B4332", NavbarBackground = "#F4FAF5",
                    NavbarText = "#1B4332", CardBackground = "#FFFFFF", InputBackground = "#FFFFFF",
                    HeroTextColor = "#1B4332", HeroTaglineColor = "#2D6A4F", IsActive = false
                },
                new Cafe.Model.Model.AppTheme
                {
                    ThemeName = "Purple (Royal Lavender)", PresetId = "purple",
                    PrimaryColor = "#7C3AED", SecondaryColor = "#A78BFA", BackgroundColor = "#F5F3FF",
                    SurfaceColor = "#FFFFFF", TextPrimary = "#2E1065", TextSecondary = "#6D28D9",
                    BorderColor = "#DDD6FE", ButtonBackground = "#7C3AED", ButtonText = "#FFFFFF",
                    SidebarBackground = "#FAF5FF", SidebarText = "#4C1D95", NavbarBackground = "#FAF5FF",
                    NavbarText = "#4C1D95", CardBackground = "#FFFFFF", InputBackground = "#FFFFFF",
                    HeroTextColor = "#4C1D95", HeroTaglineColor = "#7C3AED", IsActive = false
                },
                new Cafe.Model.Model.AppTheme
                {
                    ThemeName = "Dark (Midnight Espresso)", PresetId = "midnight",
                    PrimaryColor = "#D97706", SecondaryColor = "#F59E0B", BackgroundColor = "#14110F",
                    SurfaceColor = "#221D1A", TextPrimary = "#F5EFE6", TextSecondary = "#A89F91",
                    BorderColor = "#3B312B", ButtonBackground = "#D97706", ButtonText = "#FFFFFF",
                    SidebarBackground = "#1B1714", SidebarText = "#FDE68A", NavbarBackground = "#1B1714",
                    NavbarText = "#FDE68A", CardBackground = "#221D1A", InputBackground = "#2B2420",
                    HeroTextColor = "#FDE68A", HeroTaglineColor = "#D6C7B2", IsActive = false
                }
            };
            db.AppThemes.AddRange(presets);
            db.SaveChanges();
        }

        db.Database.ExecuteSqlRaw(@"
            CREATE TABLE IF NOT EXISTS ""weather"" (
                ""id"" SERIAL PRIMARY KEY,
                ""location"" VARCHAR(100) NOT NULL DEFAULT 'Little Talk Cafe',
                ""temperature_c"" NUMERIC(5,2) NOT NULL DEFAULT 24.0,
                ""condition"" VARCHAR(50) NOT NULL DEFAULT 'Clear',
                ""humidity"" INTEGER NOT NULL DEFAULT 50,
                ""wind_speed_kmh"" NUMERIC(6,2) NOT NULL DEFAULT 8.0,
                ""icon"" VARCHAR(20) NOT NULL DEFAULT '☀️',
                ""created_at"" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
                ""updated_at"" TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW()
            );
        ");

        if (!db.Weathers.Any())
        {
            db.Weathers.Add(WeatherService.CreateInitialEntity());
            db.SaveChanges();
        }
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Database startup schema/theme setup check");
    }
}

app.MapControllers();

app.Run();
