using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Shared.Domain.Data;
using Shared.Domain.DTOs;
using Shared.Domain.Entities;
using Shared.Infrastructure.Logging;
using Shared.Messaging;
using Shared.Messaging.Messages;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5003");

builder.Host.ConfigureSerilog("FavoritesService");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddAuthorization();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtSecret = builder.Configuration["JWT_SECRET"] ?? throw new InvalidOperationException("JWT_SECRET not configured");
        var jwtIssuer = builder.Configuration["JWT_ISSUER"] ?? "TibaHomeTask";
        var jwtAudience = builder.Configuration["JWT_AUDIENCE"] ?? "TibaHomeTaskUsers";

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var connectionString = builder.Configuration["DATABASE_CONNECTION"]
    ?? "Host=localhost;Database=Tibahometask;Username=postgres;Password=Asaf988351!@";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, b => b.MigrationsAssembly("FavoritesService")));

builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RABBITMQ_HOST"] ?? "localhost";
        var rabbitMqUser = builder.Configuration["RABBITMQ_USER"] ?? "guest";
        var rabbitMqPassword = builder.Configuration["RABBITMQ_PASSWORD"] ?? "guest";

        cfg.Host(rabbitMqHost, "/", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPassword);
        });
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();
app.UseSerilogRequestLogging();

using (var scope = app.Services.CreateScope())
{
    try
    {
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync();
        Log.Information("Database migration completed successfully");
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Error migrating database");
    }
}

app.MapPost("/api/favorites",
    [Authorize] async (
    [FromBody] CreateFavoriteRequest request,
    HttpContext httpContext,
    AppDbContext context,
    IPublishEndpoint publishEndpoint,
    ILogger<Program> logger) =>
    {
        try
        {
            var userId = Guid.Parse(httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? throw new UnauthorizedAccessException());

            logger.LogInformation("Adding favorite for user {UserId}, repo {RepoId}", userId, request.RepoId);

            var existingFavorite = await context.Favorites
                .Include(f => f.Analysis)
                .FirstOrDefaultAsync(f => f.UserId == userId && f.RepoId == request.RepoId);

            if (existingFavorite != null)
            {
                logger.LogWarning("Favorite already exists for user {UserId}, repo {RepoId}", userId, request.RepoId);
                return Results.Conflict(new { error = "Repository already favorited" });
            }

            var favorite = new Favorite
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RepoId = request.RepoId,
                Name = request.Name,
                Owner = request.Owner,
                Stars = request.Stars,
                UpdatedAt = request.UpdatedAt,
                CreatedAt = DateTime.UtcNow
            };

            context.Favorites.Add(favorite);
            await context.SaveChangesAsync();

            await publishEndpoint.Publish(new RepoFavoritedMessage
            {
                FavoriteId = favorite.Id,
                UserId = userId,
                RepoId = request.RepoId,
                Name = request.Name,
                Owner = request.Owner,
                Timestamp = DateTime.UtcNow
            });

            logger.LogInformation("Favorite added and message published for favorite {FavoriteId}", favorite.Id);

            return Results.Accepted();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error adding favorite");
            return Results.StatusCode(500);
        }
    })
.WithName("AddFavorite")
.RequireAuthorization()
.Produces(202)
.Produces(401)
.Produces(409)
.Produces(500);

app.MapGet("/api/favorites",
    [Authorize] async (
    HttpContext httpContext,
    AppDbContext context,
    ILogger<Program> logger) =>
    {
        try
        {
            var userId = Guid.Parse(httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? throw new UnauthorizedAccessException());

            logger.LogInformation("Getting favorites for user {UserId}", userId);

            var favorites = await context.Favorites
                .Include(f => f.Analysis)
                .Where(f => f.UserId == userId)
                .OrderByDescending(f => f.CreatedAt)
                .ToListAsync();

            var favoriteDtos = new List<FavoriteDto>();

            foreach (var f in favorites)
            {
                var dto = new FavoriteDto
                {
                    Id = f.Id,
                    RepoId = f.RepoId,
                    Name = f.Name,
                    Owner = f.Owner,
                    Stars = f.Stars,
                    UpdatedAt = f.UpdatedAt
                };

                if (f.Analysis != null)
                {
                    dto.Analysis = new AnalysisDto
                    {
                        License = f.Analysis.License,
                        Topics = string.IsNullOrEmpty(f.Analysis.TopicsJson)
                            ? new List<string>()
                            : JsonSerializer.Deserialize<List<string>>(f.Analysis.TopicsJson) ?? new List<string>(),
                        PrimaryLanguage = f.Analysis.PrimaryLanguage,
                        ReadmeLength = f.Analysis.ReadmeLength,
                        OpenIssues = f.Analysis.OpenIssues,
                        Forks = f.Analysis.Forks,
                        StarsSnapshot = f.Analysis.StarsSnapshot,
                        ActivityDays = f.Analysis.ActivityDays,
                        DefaultBranch = f.Analysis.DefaultBranch,
                        HealthScore = f.Analysis.HealthScore
                    };
                }

                favoriteDtos.Add(dto);
            }

            logger.LogInformation("Retrieved {Count} favorites for user {UserId}", favoriteDtos.Count, userId);

            return Results.Ok(favoriteDtos);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting favorites");
            return Results.StatusCode(500);
        }
    })
.WithName("GetFavorites")
.RequireAuthorization()
.Produces<List<FavoriteDto>>()
.Produces(401)
.Produces(500);

app.MapDelete("/api/favorites/{repoId:long}",
    [Authorize] async (
    long repoId,
    HttpContext httpContext,
    AppDbContext context,
    ILogger<Program> logger) =>
    {
        try
        {
            var userId = Guid.Parse(httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? throw new UnauthorizedAccessException());

            logger.LogInformation("Removing favorite for user {UserId}, repo {RepoId}", userId, repoId);

            var favorite = await context.Favorites
                .FirstOrDefaultAsync(f => f.UserId == userId && f.RepoId == repoId);

            if (favorite == null)
            {
                logger.LogWarning("Favorite not found for user {UserId}, repo {RepoId}", userId, repoId);
                return Results.NotFound();
            }

            context.Favorites.Remove(favorite);
            await context.SaveChangesAsync();

            logger.LogInformation("Favorite removed for user {UserId}, repo {RepoId}", userId, repoId);

            return Results.NoContent();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing favorite");
            return Results.StatusCode(500);
        }
    })
.WithName("RemoveFavorite")
.RequireAuthorization()
.Produces(204)
.Produces(401)
.Produces(404)
.Produces(500);

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "FavoritesService" }))
    .WithName("Health");

await app.RunAsync();