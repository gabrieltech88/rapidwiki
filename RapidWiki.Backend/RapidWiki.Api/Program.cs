
using System.Text.Json.Serialization;
using RapidWiki.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Api.Authentication;
using RapidWiki.Api.Collaboration;
using RapidWiki.Api.ExceptionHandlers;
using RapidWiki.Api.Notifications;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var trustRecoveryProxy = builder.AddPasswordRecoveryConfiguration();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPermissionPolicies();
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

var app = builder.Build();

app.MapControllers();
app.UseExceptionHandler(_ => {});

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

app.Run();
