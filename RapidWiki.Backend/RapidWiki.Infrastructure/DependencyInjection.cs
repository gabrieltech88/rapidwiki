using RapidWiki.Application.Atividades;
using RapidWiki.Application.Versoes;

using RapidWiki.Application.Avisos;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Application.Communication;
using RapidWiki.Application.ProcedimentoAprovacoes;
using MailKit.Security;
using RapidWiki.Infrastructure.Communication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using RapidWiki.Application.PasswordRecovery;
using RapidWiki.Infrastructure.Services.Email;
using RapidWiki.Infrastructure.Services.PasswordRecovery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RapidWiki.Application.Interfaces;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Infrastructure.Services.ProcedurePdf;
using RapidWiki.Infrastructure.Services.GmudPdf;
using RapidWiki.Infrastructure.Services.MindMapExport;
using RapidWiki.Application.MapasMentais;
using RapidWiki.Infrastructure.Storage;

namespace RapidWiki.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<RapidWikiDbContext>(options =>
            options.UseMySql(
                connectionString,
                ServerVersion.AutoDetect(connectionString)));

        services.AddIdentity<IdentityUser<Guid>, IdentityRole<Guid>>(options =>
            options.Tokens.PasswordResetTokenProvider = RecoveryTokenProvider.ProviderName)
            .AddEntityFrameworkStores<RapidWikiDbContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<RecoveryTokenProvider>(RecoveryTokenProvider.ProviderName);

        services.AddOptions<SmtpOptions>().BindConfiguration("Smtp")
            .Validate(options => options.SecurityMode == SecureSocketOptions.SslOnConnect &&
                options.Port is > 0 and <= 65535 && options.Timeout is >= 1 and <= 60 &&
                !string.IsNullOrWhiteSpace(options.Host) &&
                (string.IsNullOrWhiteSpace(options.Password) || MimeKit.MailboxAddress.TryParse(options.FromAddress, out _)),
                "Verifique as opções SMTP e mantenha SslOnConnect.")
            .ValidateOnStart();
        services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddCommunication();
        services.AddScoped<AvisoRepository>();
        services.AddScoped<IAvisoRepository>(provider => provider.GetRequiredService<AvisoRepository>());
        services.AddScoped<ICommunicationResourceAccess, AvisoNotificationAccess>();
        services.AddScoped<ICommunicationResourceAccess, AvisoRevisaoNotificationAccess>();
        services.AddHostedService<AvisoWorker>();
        services.AddScoped<IPasswordRecoveryIdentity, PasswordRecoveryIdentity>();
        services.AddSingleton<PasswordRecoveryQueue>();
        services.AddSingleton<IPasswordRecoveryQueue>(provider => provider.GetRequiredService<PasswordRecoveryQueue>());
        services.AddHostedService<PasswordRecoveryWorker>();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "RapidWiki.Auth";
            options.Cookie.HttpOnly = true;

            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.SameSite = SameSiteMode.Lax;

            //options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            //options.Cookie.SameSite = SameSiteMode.None;

            options.ExpireTimeSpan = TimeSpan.FromHours(3);

            // Exige novo login na v1.3 sem alterar selos usados nas aprovações de procedimentos.
            const string versaoDoTicket = ".rapidwiki.session-version";
            const string versaoAtual = "1.3";
            options.Events.OnSigningIn = context =>
            {
                context.Properties.Items[versaoDoTicket] = versaoAtual;
                return Task.CompletedTask;
            };

            var validarIdentity = options.Events.OnValidatePrincipal;
            options.Events.OnValidatePrincipal = async context =>
            {
                if (context.Properties.Items.TryGetValue(versaoDoTicket, out var versao) && versao == versaoAtual)
                {
                    await validarIdentity(context);
                    return;
                }

                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            };
        });

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IImageStorageService, ImageStorageService>();
        services.AddScoped<IImagemProcedimento, ImagemProcedimentoRepository>();
        services.AddScoped<IVersoesPublicadas, VersoesPublicadasRepository>();
        services.AddScoped<IAtividadesConteudo, AtividadesConteudoRepository>();

        services.AddScoped<IProcedurePdfService, ProcedurePdfService>();
        services.AddScoped<IGmudPdfService, GmudPdfService>();
        services.AddScoped<IMapaMentalExportService, MindMapExportService>();
        services.AddRoleAccess();
        services.AddScoped<IAuthService, Services.AuthenticationService>();
        services.AddScoped<IArquivoStorageService, ArquivoStorageService>();

        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IDepartamentoRepository, DepartamentoRepository>();
        services.AddScoped<IProcedimentoRepository, ProcedimentoRepository>();
        services.AddScoped<IProcedimentoAprovacaoRepository, ProcedimentoAprovacaoRepository>();
        services.AddScoped<ICommunicationResourceAccess, ProcedimentoSolicitacaoAccess>();
        services.AddScoped<ICommunicationResourceAccess, ProcedimentoDecisaoAccess>();
        services.AddScoped<ProcedimentoPublicacaoAccess>();
        services.AddScoped<MapaPublicadoAccess>();
        services.AddScoped<ArquivoDisponivelAccess>();
        services.AddScoped<ICommunicationResourceAccess>(provider => provider.GetRequiredService<ProcedimentoPublicacaoAccess>());
        services.AddScoped<ICommunicationResourceAccess>(provider => provider.GetRequiredService<MapaPublicadoAccess>());
        services.AddScoped<ICommunicationResourceAccess>(provider => provider.GetRequiredService<ArquivoDisponivelAccess>());
        services.AddScoped<ICommunicationResourceAccess, AvisoAutomaticoNotificationAccess>();
        services.AddScoped<IAvisoAutomatico, AvisoAutomatico>();
        services.AddScoped<IProcedimentoRascunhoRepository, ProcedimentoRascunhoRepository>();
        services.AddScoped<IArquivoRepository, ArquivoRepository>();
        services.AddScoped<IMapaMentalRepository, MapaMentalRepository>();
        services.AddScoped<IGmudRepository, GmudRepository>();
        services.AddScoped<RapidWiki.Application.Gmuds.IGmudCatalogRepository, GmudCatalogRepository>();
        services.AddScoped<ICategoriaAvisoRepository, CategoriaAvisoRepository>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<DatabaseSeeder>();
        services.AddSingleton<MySqlConnectivity>();

        return services;
    }
}



