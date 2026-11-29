using Microsoft.EntityFrameworkCore;
using Notification.Api.Common;
using Notification.Api.Extensions;
using Notification.Application;
using Notification.Infrastructure;
using Notification.Infrastructure.Persistence;
using Notification.Api.Hubs;

var builder = WebApplication.CreateBuilder(args);

// 1. Service Defaults (Observability, Swagger, JSON options, exception handling)
builder.Services.AddServiceDefaults(builder.Configuration, "notification-service");

// 2. Application & Infrastructure Dependency Injection
builder.Services.AddAuctionNotificationAuth(builder.Configuration);
builder.Services.AddNotificationHubAuth(builder.Configuration);
builder.Services.AddSignalR();
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// 3. REST Services
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ApiValidationProblemFactory.Create;
    });

var app = builder.Build();

// 4. Default Middleware Pipeline (Exception Handler, Internal auth, Swagger UI)
app.UseServiceDefaults();
app.UseAuthentication();
app.UseAuthorization();

// Shared databases are migrated through a reviewed procedure, never by default on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        var applyMigrationsOnStartup = builder.Configuration.GetValue("DatabaseInitialization:ApplyMigrationsOnStartup", false);
        if (applyMigrationsOnStartup && app.Environment.IsProduction())
        {
            app.Logger.LogWarning("Startup migrations are disabled in Production; use the reviewed migration procedure.");
        }
        else if (applyMigrationsOnStartup && db.Database.IsRelational())
        {
            db.Database.Migrate();
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning("Database migration deferred on startup: {Message}", ex.Message);
    }
}

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications").RequireAuthorization(NotificationHubAuth.Policy);
app.MapNotificationHealth();

app.Run();
