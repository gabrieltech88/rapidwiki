using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Collaboration;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Api.Logging;
using RapidWiki.Api.Notifications;
using RapidWiki.Api.Observability;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure;
using RapidWiki.Infrastructure.Persistence;
using Serilog;

using var startupLogger = ApplicationLog.Configure().CreateLogger();
Log.Logger = startupLogger;
try
{
    var builder = WebApplication.CreateBuilder(args);
    Log.Logger = ApplicationLog.Configure(ApplicationLog.GetDirectory(builder)).CreateLogger();
    Log.Information("Inicializando a RapidWiki.");
    builder.Services.AddSerilog(Log.Logger);
    await RunApiAsync(builder);
}
catch (Exception error) when (error is not HostAbortedException)
{
    Log.Fatal(error, "Falha ao executar a RapidWiki.");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

static async Task RunApiAsync(WebApplicationBuilder builder)
{
    var trustRecoveryProxy = builder.AddPasswordRecoveryConfiguration();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddPermissionPolicies();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton(new ApiHealthMetrics(TimeProvider.System));
    builder.Services.AddHostedService<ApiHealthSampler>();
    NotificationSession.Register(builder.Services);
    builder.Services.AddAutoMapper( cfg => { }, AppDomain.CurrentDomain.GetAssemblies());

    builder.Services.AddControllers().AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    });
    builder.Services.AddMediatR(cfg =>
    {
        cfg.RegisterServicesFromAssembly(typeof(CreateUsuarioHandler).Assembly);
    });

    builder.Services.AddExceptionHandler<ArgumentNullExceptionHandler>();
    builder.Services.AddExceptionHandler<UnauthorizedAccessExceptionHandler>();
    builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
    builder.Services.AddExceptionHandler<GmudExceptionHandler>();
    builder.Services.AddProblemDetails();

    builder.Services.AddScoped<ICurrentUser, CurrentUser>();

    builder.Services.AddOpenApi();
    builder.Services.AddSingleton<MindMapRooms>();
    builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 600 * 1024);
    string[] frontendOrigins = ["http://localhost:5173", "https://rapidwiki.backbonne.com.br"];

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
        {
            policy
                .WithOrigins(frontendOrigins)
                .WithExposedHeaders("Content-Disposition")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });

    await using var app = builder.Build();

    app.MapControllers();
    app.UseMiddleware<RequestLogMiddleware>();
    app.UseExceptionHandler(_ => {});
    app.UseRouting();

    if (trustRecoveryProxy) app.UseForwardedHeaders();
    app.UseHttpsRedirection();

    app.UseCors("Frontend");
    app.UseRateLimiter();

    app.Use(async (context, next) =>
    {
        if ((context.Request.Path.StartsWithSegments("/app/v1/hubs/mind-maps") ||
             context.Request.Path.StartsWithSegments(NotificationHub.Path)) &&
            context.Request.Headers.TryGetValue("Origin", out var origin) &&
            !frontendOrigins.Contains(origin.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next();
    });

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();


    app.MapHub<MindMapHub>("/app/v1/hubs/mind-maps", options => options.CloseOnAuthenticationExpiration = true);
    app.MapHub<NotificationHub>(NotificationHub.Path, options => options.CloseOnAuthenticationExpiration = true);

    await using (var scope = app.Services.CreateAsyncScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<RapidWikiDbContext>();
        await dbContext.Database.MigrateAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync();
    }

    await app.StartAsync();
    Log.Information("RapidWiki inicializada.");
    await app.WaitForShutdownAsync();
}
