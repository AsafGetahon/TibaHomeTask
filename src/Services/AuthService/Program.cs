using BCrypt.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Shared.Domain.Data;
using Shared.Domain.DTOs;
using Shared.Domain.Entities;
using Shared.Infrastructure.Auth;
using Shared.Infrastructure.Logging;
using System;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5001");

builder.Host.ConfigureSerilog("AuthService");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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
    ?? "Host=localhost;Database=tibahometask;Username=postgres;Password=Asaf988351!@";

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, b => b.MigrationsAssembly("AuthService")));

builder.Services.AddSingleton<IJwtService, JwtService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");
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

app.MapPost("/auth/register", async (
    [FromBody] LoginRequest request,
    AppDbContext context,
    IJwtService jwtService,
    ILogger<Program> logger) =>
{
    try
    {
        logger.LogInformation("Registration attempt for email: {Email}", request.Email);

        var existingUser = await context.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email);

        if (existingUser != null)
        {
            logger.LogWarning("Registration failed - email already exists: {Email}", request.Email);
            return Results.BadRequest(new { error = "Email already registered" });
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            CreatedAt = DateTime.UtcNow
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        var token = jwtService.GenerateToken(user.Id, user.Email);

        logger.LogInformation("User registered successfully: {UserId}", user.Id);

        return Results.Ok(new LoginResponse
        {
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddHours(24)
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error during registration");
        return Results.StatusCode(500);
    }
})
.WithName("Register")
.Produces<LoginResponse>()
.Produces(400)
.Produces(500);

app.MapPost("/auth/login", async (
    [FromBody] LoginRequest request,
    AppDbContext context,
    IJwtService jwtService,
    ILogger<Program> logger) =>
{
    try
    {
        logger.LogInformation("Login attempt for email: {Email}", request.Email);

        var user = await context.Users
            .FirstOrDefaultAsync(u => u.Email == request.Email);

        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Login failed for email: {Email}", request.Email);
            return Results.Unauthorized();
        }

        var token = jwtService.GenerateToken(user.Id, user.Email);

        logger.LogInformation("User logged in successfully: {UserId}", user.Id);

        return Results.Ok(new LoginResponse
        {
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddHours(24)
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error during login");
        return Results.StatusCode(500);
    }
})
.WithName("Login")
.Produces<LoginResponse>()
.Produces(401)
.Produces(500);

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "AuthService" }))
    .WithName("Health");

await app.RunAsync();