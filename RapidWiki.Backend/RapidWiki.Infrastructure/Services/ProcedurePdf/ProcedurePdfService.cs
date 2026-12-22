using System.Globalization;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.GetProcedimentoById;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Services.ProcedurePdf;

internal sealed class ProcedurePdfService(
    IImageStorageService storage, IImagemProcedimento imagens, IConfiguration configuration, IHostEnvironment environment,
    ILogger<ProcedurePdfService> logger) : IProcedurePdfService
{
    private static readonly SemaphoreSlim Exports = new(2, 2);
    private static readonly Lazy<Image> Logo = new(() =>
    {
        using var stream = typeof(ProcedurePdfService).Assembly.GetManifestResourceStream(
            "RapidWiki.Infrastructure.Services.ProcedurePdf.logo_rapid.png")
            ?? throw new InvalidOperationException("Logo do modelo de PDF ausente.");
        return Image.FromStream(stream);
    });

    public async Task<byte[]> GenerateAsync(
        GetProcedimentoByIdResult procedure, string requestOrigin, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Exports.Wait(0))
            throw new ProcedurePdfUnavailableException();

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;

        try
        {
            QuestPDF.Settings.License = GetLicense(configuration, environment);
            var origin = configuration["ProcedurePdf:PublicBaseUrl"] ?? requestOrigin;
            var content = new ProcedurePdfContent(storage, imagens, new Uri(origin, UriKind.Absolute), token);
            var markup = await content.RenderAsync(procedure.Conteudo);
            // The standalone parser has no resource loader. Only the internal image bytes are passed to QuestPDF.
            using var document = await new HtmlParser().ParseDocumentAsync(markup, token);
            using var layout = new ProcedurePdfLayout(content, token);
            var pdf = Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.PageColor(Colors.White);
                page.MarginHorizontal(15, Unit.Millimetre);
                page.MarginTop(6, Unit.Millimetre);
                page.MarginBottom(4, Unit.Millimetre);
                page.DefaultTextStyle(TextStyle.Default.FontFamily("Lato").FontSize(10.5f)
                    .FontColor("#232529").LineHeight(1.45f));
                page.Header().Height(19, Unit.Millimetre).Element(ComposeHeader);
                page.Content().Column(column =>
                {
                    column.Item().Element(item => ComposeDetails(item, procedure));
                    layout.Compose(column, document.Body!.ChildNodes);
                });
                page.Footer().Height(16, Unit.Millimetre).AlignBottom().Element(ComposeFooter);
            })).GeneratePdf();

            token.ThrowIfCancellationRequested();
            return pdf;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("A renderização de PDF atingiu o limite de tempo.");
            throw new ProcedurePdfUnavailableException();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning("O QuestPDF não conseguiu gerar o PDF ({ErrorType}).", exception.GetType().Name);
            throw new ProcedurePdfUnavailableException();
        }
        finally
        {
            Exports.Release();
        }
    }

    internal static LicenseType GetLicense(IConfiguration configuration, IHostEnvironment environment) => configuration["ProcedurePdf:License"]?.Trim().ToUpperInvariant() switch
    {
        null or "" or "EVALUATION" when environment.IsDevelopment() => LicenseType.Evaluation,
        "COMMUNITY" => LicenseType.Community,
        "PROFESSIONAL" => LicenseType.Professional,
        "ENTERPRISE" => LicenseType.Enterprise,
        _ => throw new InvalidOperationException("Configure uma licença QuestPDF autorizada para este ambiente."),
    };

    internal static void ComposeHeader(IContainer container)
    {
        container.AlignTop().BorderBottom(0.7f).BorderColor("#e5a928").PaddingBottom(2, Unit.Millimetre)
            .Row(row =>
            {
                row.ConstantItem(36, Unit.Millimetre).Image(Logo.Value).FitWidth();
                row.RelativeItem().AlignMiddle().DefaultTextStyle(x => x.LineHeight(1.25f))
                    .Column(column =>
                    {
                        column.Item().AlignRight().Text("RapidWiki").FontSize(10).Bold();
                        column.Item().AlignRight().Text("Documentação interna").FontSize(8.5f).FontColor("#454952");
                    });
            });
    }

    internal static void ComposeFooter(IContainer container)
    {
        container.BorderTop(0.6f).BorderColor("#dddfe4").PaddingTop(1.5f, Unit.Millimetre)
            .DefaultTextStyle(x => x.FontSize(8.5f).FontColor("#454952")).Row(row =>
            {
                row.RelativeItem().Text("Rapid Fibra · Uso interno");
                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
    }

    private static void ComposeDetails(IContainer container, GetProcedimentoByIdResult procedure)
    {
        var departments = string.Join(", ", procedure.Departamentos.Select(item => item.Nome));
        container.PaddingBottom(6, Unit.Millimetre).Column(column =>
        {
            column.Item().PaddingBottom(3, Unit.Millimetre).Text(procedure.Titulo).FontSize(24).LineHeight(1.15f).Bold();
            if (!string.IsNullOrWhiteSpace(procedure.Descricao))
                column.Item().PaddingBottom(4, Unit.Millimetre).Text(procedure.Descricao).FontColor("#454952");

            column.Item().Background("#f7f7f8").BorderLeft(1.5f).BorderColor("#f5a400")
                .PaddingVertical(2.5f, Unit.Millimetre).PaddingHorizontal(3.5f, Unit.Millimetre)
                .DefaultTextStyle(x => x.FontSize(9).FontColor("#454952")).Column(details =>
                {
                    details.Spacing(1.5f);
                    Detail(details, "Departamentos", departments.Length > 0 ? departments : "—");
                    Detail(details, "Autor", procedure.Autor.Nome);
                    Detail(details, "Última atualização", procedure.AtualizadoEm.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                });
        });
    }

    private static void Detail(ColumnDescriptor column, string label, string value) => column.Item().Text(text =>
    {
        text.Span(label).Bold().FontColor("#232529");
        text.Span($" · {value}");
    });
}
