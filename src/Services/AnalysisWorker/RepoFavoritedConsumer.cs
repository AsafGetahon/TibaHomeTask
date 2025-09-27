using MassTransit;
using Microsoft.EntityFrameworkCore;
using Octokit;
using Polly;
using Shared.Domain.Data;
using Shared.Domain.Entities;
using Shared.Messaging;
using Shared.Messaging.Messages;
using System.Text.Json;

namespace AnalysisWorker;

public class RepoFavoritedConsumer : IConsumer<RepoFavoritedMessage>
{
    private readonly AppDbContext _context;
    private readonly IGitHubClient _githubClient;
    private readonly ILogger<RepoFavoritedConsumer> _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public RepoFavoritedConsumer(
        AppDbContext context,
        IGitHubClient githubClient,
        ILogger<RepoFavoritedConsumer> logger,
        IPublishEndpoint publishEndpoint)
    {
        _context = context;
        _githubClient = githubClient;
        _logger = logger;
        _publishEndpoint = publishEndpoint;
    }

    public async Task Consume(ConsumeContext<RepoFavoritedMessage> context)
    {
        var message = context.Message;
        _logger.LogInformation("Processing analysis for favorite {FavoriteId}, repo {RepoId}",
            message.FavoriteId, message.RepoId);

        try
        {
            var existingAnalysis = await _context.Analyses
                .FirstOrDefaultAsync(a => a.FavoriteId == message.FavoriteId);

            if (existingAnalysis != null)
            {
                _logger.LogWarning("Analysis already exists for favorite {FavoriteId}", message.FavoriteId);
                return;
            }

            var retryPolicy = Policy
                .Handle<RateLimitExceededException>()
                .Or<ApiException>()
                .WaitAndRetryAsync(
                    3,
                    retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                    (exception, timeSpan, retryCount, context) =>
                    {
                        _logger.LogWarning(exception,
                            "Retry {RetryCount} after {TimeSpan}s for repo {RepoId}",
                            retryCount, timeSpan.TotalSeconds, message.RepoId);
                    });

            var (repository, readme, languages) = await retryPolicy.ExecuteAsync(async () =>
            {
                var repo = await _githubClient.Repository.Get(message.Owner, message.Name);

                string readmeContent = "";
                try
                {
                    var readmeData = await _githubClient.Repository.Content.GetReadme(message.Owner, message.Name);
                    readmeContent = readmeData.Content ?? "";
                }
                catch (NotFoundException)
                {
                    _logger.LogDebug("No README found for repo {Owner}/{Name}", message.Owner, message.Name);
                }

                var langs = await _githubClient.Repository.GetAllLanguages(message.Owner, message.Name);

                return (repo, readmeContent, langs);
            });

            var daysSinceLastPush = repository.PushedAt.HasValue
                ? (int)(DateTime.UtcNow - repository.PushedAt.Value.UtcDateTime).TotalDays
                : 365;

            var healthScore = CalculateHealthScore(
                repository.StargazersCount,
                repository.ForksCount,
                repository.OpenIssuesCount,
                daysSinceLastPush,
                !string.IsNullOrEmpty(readme),
                repository.License != null
            );

            var analysis = new Analysis
            {
                Id = Guid.NewGuid(),
                FavoriteId = message.FavoriteId,
                License = repository.License?.SpdxId,
                TopicsJson = JsonSerializer.Serialize(repository.Topics ?? new List<string>()),
                PrimaryLanguage = languages.FirstOrDefault().Name,
                ReadmeLength = readme.Length,
                OpenIssues = repository.OpenIssuesCount,
                Forks = repository.ForksCount,
                StarsSnapshot = repository.StargazersCount,
                ActivityDays = daysSinceLastPush,
                DefaultBranch = repository.DefaultBranch ?? "main",
                HealthScore = healthScore,
                CreatedAt = DateTime.UtcNow
            };

            _context.Analyses.Add(analysis);
            await _context.SaveChangesAsync();

            await _publishEndpoint.Publish(new AnalysisReadyMessage
            {
                FavoriteId = message.FavoriteId,
                UserId = message.UserId,
                RepoId = message.RepoId,
                HealthScore = healthScore,
                Timestamp = DateTime.UtcNow
            });

            _logger.LogInformation("Analysis completed for favorite {FavoriteId} with health score {HealthScore}",
                message.FavoriteId, healthScore);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing analysis for favorite {FavoriteId}", message.FavoriteId);

            await _publishEndpoint.Publish(new AnalysisFailedMessage
            {
                FavoriteId = message.FavoriteId,
                Reason = ex.Message,
                Timestamp = DateTime.UtcNow
            });

            throw;
        }
    }

    private double CalculateHealthScore(int stars, int forks, int openIssues, int daysSinceLastPush, bool hasReadme, bool hasLicense)
    {
        double score = 0;

        score += Math.Min(stars * 0.01, 30);

        score += Math.Min(forks * 0.05, 20);

        if (openIssues > 0)
        {
            var issueRatio = (double)stars / openIssues;
            score += Math.Min(issueRatio * 2, 15);
        }
        else
        {
            score += 15;
        }

        if (daysSinceLastPush <= 30)
            score += 20;
        else if (daysSinceLastPush <= 90)
            score += 10;
        else if (daysSinceLastPush <= 180)
            score += 5;

        if (hasReadme)
            score += 10;

        if (hasLicense)
            score += 5;

        return Math.Min(Math.Round(score, 2), 100);
    }
}