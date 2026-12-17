using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Communication;

namespace RapidWiki.Infrastructure.Communication;

internal static class CommunicationRegistration
{
    public static void AddCommunication(this IServiceCollection services)
    {
        services.AddScoped<CommunicationStore>();
        services.AddScoped<ICommunicationOutbox>(provider => provider.GetRequiredService<CommunicationStore>());
        services.AddScoped<ICommunicationReader>(provider => provider.GetRequiredService<CommunicationStore>());
        services.AddScoped<ICommunicationResourceAccess, GmudInitialValidationAccess>();
        services.AddScoped<ICommunicationResourceAccess, GmudNotificationAccess>();
        services.AddScoped<ICommunicationResourceAccess, GmudValidationAccess>();
        services.AddScoped<ICommunicationResourceAccess, GmudReminderAccess>();
        services.AddScoped<ICommunicationResourceAccess, GmudFinalValidationAccess>();
        services.AddScoped<INotificationCenter, NotificationCenter>();
        services.AddScoped<CommunicationProcessor>();
        services.AddHostedService<CommunicationWorker>();
    }
}
