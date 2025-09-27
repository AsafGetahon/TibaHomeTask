using AnalysisWorker;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Octokit;
using Shared.Domain.Data;
using Shared.Infrastructure.Logging;

var builder = Host.CreateDefaultBuilder(args)
    .ConfigureSerilog("AnalysisWorker")
    .ConfigureServices((context, services) =>
    {
        var connectionString = context.Configuration["DATABASE_CONNECTION"]
            ?? "Host=localhost;Database=Tibahometask;Username=postgres;Password=Asaf988351!@";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, b => b.MigrationsAssembly("AnalysisWorker")));

        services.AddSingleton<IGitHubClient>(provider =>
        {
            var githubToken = context.Configuration["GITHUB_TOKEN"];
            var client = new GitHubClient(new ProductHeaderValue("TibaHomeTask"));

            if (!string.IsNullOrEmpty(githubToken))
            {
                var tokenAuth = new Credentials(githubToken);
                client.Credentials = tokenAuth;
            }

            return client;
        });

        services.AddMassTransit(x =>
        {
            x.AddConsumer<RepoFavoritedConsumer>();

            x.UsingRabbitMq((massTransitContext, cfg) =>
            {
                var rabbitMqHost = context.Configuration["RABBITMQ_HOST"] ?? "localhost";
                var rabbitMqUser = context.Configuration["RABBITMQ_USER"] ?? "guest";
                var rabbitMqPassword = context.Configuration["RABBITMQ_PASSWORD"] ?? "guest";

                cfg.Host(rabbitMqHost, "/", h =>
                {
                    h.Username(rabbitMqUser);
                    h.Password(rabbitMqPassword);
                });

                cfg.ReceiveEndpoint("repo-favorited-queue", e =>
                {
                    e.ConfigureConsumer<RepoFavoritedConsumer>(massTransitContext);
                    e.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5)));
                    e.UseInMemoryOutbox();
                });
            });
        });

        services.AddHostedService<Worker>();
    });

var host = builder.Build();

using (var scope = host.Services.CreateScope())
{
    try
    {
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync();
        Console.WriteLine("Database migration completed successfully");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error migrating database: {ex.Message}");
    }
}

await host.RunAsync();