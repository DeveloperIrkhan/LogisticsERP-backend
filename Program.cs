using LogisticsERP.API.Data;
using LogisticsERP.API.Helpers;
using LogisticsERP.API.interfaces;
using LogisticsERP.API.Models;
using LogisticsERP.API.Repositories;
using LogisticsERP.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;


var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = LicenseType.Community;

// configuring swagger UI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Version = "v1",
        Title = "Logestics ERP API",
        Description = "API for Logestics ERP System"
    });
});

// ── CORS ────────────────────────────────────────────────────
// Allowed browser origins come from configuration so production hosts do not
// need a code change. Development falls back to the local Next.js dev server.
var allowedOrigins = builder.Configuration
    .GetSection("CorsSettings:AllowedOrigins")
    .Get<string[]>();
if (allowedOrigins is null || allowedOrigins.Length == 0)
{
    allowedOrigins = new[] { "http://localhost:3000", "https://localhost:3000" };
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        });
});

// ── Rate limiting ───────────────────────────────────────────
// Applied to authentication endpoints to slow down credential stuffing and
// password-reset abuse. Keyed per client IP address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

// ── JWT Authentication ──────────────────────────────────────
var jwtSecret = builder.Configuration["JwtSettings:Secret"]
    ?? throw new InvalidOperationException("JwtSettings:Secret is not configured.");
var jwtIssuer = builder.Configuration["JwtSettings:Issuer"] ?? "LogisticsERP.API";
var jwtAudience = builder.Configuration["JwtSettings:Audience"] ?? "LogisticsERP.Client";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
    };
});

// Secure by default: every endpoint requires an authenticated user unless it
// is explicitly marked [AllowAnonymous] (login, register, password reset, ...).
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});


// Add services to the container.
builder.Services.AddScoped(typeof(IGenericRepo<>), typeof
    (GenericRepo<>));
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IMaintenanceService, MaintenanceService>();
builder.Services.AddScoped<IDriverService, DriverService>();
builder.Services.AddScoped<ICloudinaryService, CloudinaryService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IFuelService, FuelService>();
builder.Services.AddScoped<IDutyLogService, DutyLogService>();
builder.Services.AddScoped<IOvertimeService, OvertimeService>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IItemPurchaseService, ItemPurchaseService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IRosterService, RosterService>();
builder.Services.AddScoped<IItemSaleService, ItemSaleService>();
builder.Services.AddScoped<IGenericRepo<DutyRoster>, GenericRepo<DutyRoster>>();
// Add repositories to the container
builder.Services.AddScoped<IGenericRepo<DutyRosterEntry>, GenericRepo<DutyRosterEntry>>();
builder.Services.AddScoped<IRosterRepo, RosterRepo>();
builder.Services.AddScoped<IExpenseRepo, ExpenseRepo>();
builder.Services.AddScoped<IDutyRepo, DutyLogRepo>();
builder.Services.AddScoped<IVehicleRepo, VehicleRepo>();
builder.Services.AddScoped<IDriverRepo, DriverRepo>();
builder.Services.AddScoped<IMaintenanceRepo, MaintenanceRepo>();
builder.Services.AddScoped<IFuelRepo, FuelRepo>();
builder.Services.AddScoped<IOvertimeRepo, OvertimeRepo>();
builder.Services.AddScoped<IItemRepo, ItemRepo>();
builder.Services.AddScoped<IItemPurchaseRepo, ItemPurchaseRepo>();
builder.Services.AddScoped<IItemSaleRepo, ItemSaleRepo>();

// Add AutoMapper
builder.Services.AddAutoMapper(_mapper => _mapper.AddProfile<MapperProfile>()
);
//registering connection string
string connectionString = builder.Configuration
    .GetConnectionString("defaultConnection") ?? throw new
    InvalidOperationException("Connection string 'defaultConnection' not found.");
builder.Services.AddOpenApi();
builder.Services.AddControllers()
      .AddJsonOptions(options =>
      {
          options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
          options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
          options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
      });
builder.Services.AddDbContext<AppDbContext>
(options => options.UseNpgsql(connectionString));

var app = builder.Build();

// Wire the server-side error log used by ServiceBaseFunctions.
ErrorLog.Initialize(app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("LogisticsERP.ServiceErrors"));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(e =>
    {
        e.SwaggerEndpoint("/swagger/v1/swagger.json", "Logestics ERP API V1");
        e.RoutePrefix = string.Empty; // Set Swagger UI at the app's root
    });
    app.MapOpenApi().AllowAnonymous();
}
app.UseCors("AllowFrontend");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

// Applying migrations / seeding on every startup is convenient in development
// but risky in production (multiple instances racing, surprise schema changes).
// It is opt-in via Database:RunMigrationsOnStartup.
var runMigrationsOnStartup = builder.Configuration.GetValue<bool>("Database:RunMigrationsOnStartup");
if (runMigrationsOnStartup)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        var pendingMigrations = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pendingMigrations.Count > 0)
        {
            logger.LogInformation("Applying {Count} pending migration(s): {Migrations}",
                pendingMigrations.Count, string.Join(", ", pendingMigrations));
            await db.Database.MigrateAsync();
        }

        await DataSeeder.SeedAsync(db, app.Configuration, logger);
        logger.LogInformation("Startup seeding completed (roles + default admin check).");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Startup migration/seeding failed. The API will still start, " +
            "but auth-related tables/data may be missing until this is fixed.");
    }
}

app.Run();
