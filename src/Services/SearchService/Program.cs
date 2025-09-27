using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Octokit;
using Polly;
using Polly.Extensions.Http;
using Serilog;
using Shared.Domain.DTOs;
using Shared.Infrastructure.Caching;
using Shared.Infrastructure.Logging;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5002");

builder.Host.ConfigureSerilog("SearchService");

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

builder.Services.AddSingleton<ICacheService, RedisCacheService>();
builder.Services.AddSingleton<IGitHubClient>(provider =>
{
    var githubToken = builder.Configuration["GITHUB_TOKEN"];
    var client = new GitHubClient(new ProductHeaderValue("TibaHomeTask"));

    if (!string.IsNullOrEmpty(githubToken))
    {
        var tokenAuth = new Credentials(githubToken);
        client.Credentials = tokenAuth;
    }

    return client;
});

builder.Services.AddSingleton<IRateLimitService, RateLimitService>();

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

app.MapGet("/api/search",
    [Authorize] async (
    [FromQuery] string q,
    HttpContext httpContext,
    IGitHubClient githubClient,
    ICacheService cache,
    IRateLimitService rateLimiter,
    ILogger<Program> logger) =>
    {
        try
        {
            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var userIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            logger.LogInformation("Search request from user {UserId} for query: {Query}", userId, q);

            var rateLimitKey = $"rate_limit:{userId ?? userIp}";
            var isAllowed = await rateLimiter.AllowRequestAsync(rateLimitKey, 10, TimeSpan.FromMinutes(1));

            if (!isAllowed)
            {
                logger.LogWarning("Rate limit exceeded for {Key}", rateLimitKey);
                return Results.StatusCode(429);
            }

            var cacheKey = $"search:{q.ToLowerInvariant()}";
            var cachedResults = await cache.GetAsync<List<SearchResultDto>>(cacheKey);

            if (cachedResults != null)
            {
                logger.LogDebug("Returning cached results for query: {Query}", q);
                return Results.Ok(cachedResults);
            }

            var searchRequest = new SearchRepositoriesRequest(q)
            {
                PerPage = 20,
                Page = 1,
                SortField = RepoSearchSort.Stars,
                Order = SortDirection.Descending
            };

            var searchResults = await githubClient.Search.SearchRepo(searchRequest);

            var results = searchResults.Items.Select(repo => new SearchResultDto
            {
                RepoId = repo.Id,
                Name = repo.Name,
                Owner = repo.Owner.Login,
                Stars = repo.StargazersCount,
                UpdatedAt = repo.UpdatedAt.UtcDateTime,
                Description = repo.Description ?? string.Empty,
                Language = repo.Language,
                HtmlUrl = repo.HtmlUrl
            }).ToList();

            await cache.SetAsync(cacheKey, results, TimeSpan.FromSeconds(120));

            logger.LogInformation("Search completed successfully for query: {Query}, found {Count} results", q, results.Count);

            return Results.Ok(results);
        }
        catch (RateLimitExceededException ex)
        {
            logger.LogWarning(ex, "GitHub API rate limit exceeded");
            return Results.StatusCode(503);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error searching repositories");
            return Results.StatusCode(500);
        }
    })
.WithName("SearchRepositories")
.RequireAuthorization()
.Produces<List<SearchResultDto>>()
.Produces(401)
.Produces(429)
.Produces(500);

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "SearchService" }))
    .WithName("Health");

await app.RunAsync();

public interface IRateLimitService
{
    Task<bool> AllowRequestAsync(string key, int limit, TimeSpan window);
}

public class RateLimitService : IRateLimitService
{
    private readonly ICacheService _cache;
    private readonly ILogger<RateLimitService> _logger;

    public RateLimitService(ICacheService cache, ILogger<RateLimitService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<bool> AllowRequestAsync(string key, int limit, TimeSpan window)
    {
        try
        {
            var count = await _cache.IncrementAsync(key, window);
            return count <= limit;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking rate limit for key {Key}", key);
            return true;
        }
    }
}