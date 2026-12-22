using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Interfaces;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RapidWiki.Application.MapasMentais;

public sealed record DocumentoMapaMental(int SchemaVersion, IReadOnlyList<NoMapaMental> Nos,
    IReadOnlyList<ConexaoMapaMental> Conexoes, Guid? NoCentralId = null, VisualMapaMental? Visual = null);

public sealed record NoMapaMental(Guid Id, string Tipo, string Texto, double X, double Y,
    double Largura, double Altura, string? Descricao = null, string? CorFundo = null,
    string? CorTexto = null, string? CorBorda = null, string? Estilo = null, Guid? ProcedimentoId = null,
    AparenciaMapaMental? Aparencia = null, int? Ordem = null);

public sealed record ConexaoMapaMental(Guid Id, string Tipo, Guid? OrigemId = null, Guid? DestinoId = null,
    string? PontoOrigem = null, string? PontoDestino = null, string? Linha = null,
    string? Cor = null, double? Espessura = null, string? Rotulo = null, string? Marcador = null,
    CoordenadaMapaMental? OrigemLivre = null, CoordenadaMapaMental? DestinoLivre = null,
    string? Trajeto = null, double? Opacidade = null, bool? SetaInicial = null, bool? SetaFinal = null, int? Ordem = null,
    CoordenadaMapaMental? PontoTrajeto = null);

public sealed record CoordenadaMapaMental(double X, double Y);

public sealed record AparenciaMapaMental(double? EspessuraBorda = null, string? LinhaBorda = null,
    double? Opacidade = null, double? Fonte = null, string? Alinhamento = null,
    bool? Negrito = null, bool? Italico = null, bool? Sublinhado = null);

public sealed record VisualMapaMental(string? Direcao = null);

internal static class DocumentoMapaMentalJson
{
    internal static async Task<DocumentoMapaMental> FiltrarVinculosAsync(DocumentoMapaMental documento,
        IMapaMentalRepository repositorio, ICurrentUser usuario, CancellationToken ct)
    {
        var ids = documento.Nos.Select(no => no.ProcedimentoId).OfType<Guid>().Distinct().ToArray();
        var acessiveis = ids.Length > 0 && usuario.HasPermission(Permissions.Procedimentos.Consultar)
            ? await repositorio.ObterProcedimentosPublicadosAcessiveisAsync(ContentAccess.From(usuario), ids, ct)
            : [];
        return documento with
        {
            Nos = documento.Nos.Select(no => no.ProcedimentoId is { } id && !acessiveis.Contains(id)
                ? no with { ProcedimentoId = null }
                : no).ToArray()
        };
    }

    private const int MaxBytes = 256 * 1024;
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false
    };

    public static DocumentoMapaMental Validar(JsonElement elemento)
    {
        if (elemento.ValueKind != JsonValueKind.Object ||
            Encoding.UTF8.GetByteCount(elemento.GetRawText()) > MaxBytes)
            throw MapaMentalException.Invalido("O conteúdo deve ser um objeto JSON de até 256 KiB.");

        DocumentoMapaMental documento;
        try
        {
            documento = elemento.Deserialize<DocumentoMapaMental>(Opcoes)!;
        }
        catch (JsonException)
        {
            throw MapaMentalException.Invalido("O conteúdo não corresponde ao schema do mapa mental.");
        }

        var livre = documento.SchemaVersion == 2;
        if (documento.SchemaVersion is not (1 or 2) || documento.Nos is not { Count: <= 300 } ||
            documento.Conexoes is not { Count: <= 900 } ||
            (!livre && documento.NoCentralId is null) ||
            documento.Visual?.Direcao is not (null or "direita" or "esquerda" or "abaixo" or "acima"))
            throw MapaMentalException.Invalido("Schema, quantidade de elementos ou direção do mapa inválidos.");

        var nos = new HashSet<Guid>();
        var hierarquia = new HashSet<Guid>();
        foreach (var no in documento.Nos)
        {
            if (no is null || no.Id == Guid.Empty || !nos.Add(no.Id) ||
                !TipoValido(no, documento.NoCentralId, livre) ||
                no.Texto is null || no.Texto.Length > (livre ? 4000 : 200) ||
                (!livre && string.IsNullOrWhiteSpace(no.Texto)) ||
                no.Descricao?.Length > 2000 || no.ProcedimentoId == Guid.Empty ||
                (no.ProcedimentoId.HasValue && no.Tipo is "texto" or "nota") ||
                !CoordenadasValidas(no.X, no.Y) ||
                !Dentro(no.Largura, 16, 4096) || !Dentro(no.Altura, 16, 4096) ||
                !CorValida(no.CorFundo) || !CorValida(no.CorTexto) || !CorValida(no.CorBorda) ||
                !EstiloValido(no.Estilo, livre) || !AparenciaValida(no.Aparencia) ||
                no.Ordem is < -1000000 or > 1000000 || (!livre && (no.Aparencia is not null || no.Ordem.HasValue)))
                throw MapaMentalException.Invalido("O mapa contém um elemento inválido ou duplicado.");

            if (no.Tipo is "central" or "secundario") hierarquia.Add(no.Id);
        }

        if (documento.NoCentralId is { } central && !hierarquia.Contains(central))
            throw MapaMentalException.Invalido("O identificador central deve apontar para um nó central válido.");
        if (documento.NoCentralId is null && hierarquia.Count != 0)
            throw MapaMentalException.Invalido("Ramificações hierárquicas exigem um nó central.");

        var conexoes = new HashSet<Guid>();
        var pais = new Dictionary<Guid, Guid>();
        foreach (var conexao in documento.Conexoes)
        {
            if (conexao is null || conexao.Id == Guid.Empty || !conexoes.Add(conexao.Id) ||
                !ExtremidadeValida(conexao.OrigemId, conexao.OrigemLivre, conexao.PontoOrigem, nos, livre) ||
                !ExtremidadeValida(conexao.DestinoId, conexao.DestinoLivre, conexao.PontoDestino, nos, livre) ||
                (conexao.OrigemId.HasValue && conexao.OrigemId == conexao.DestinoId) ||
                conexao.Tipo is not ("ramificacao" or "personalizada") ||
                conexao.Linha is not (null or "continua" or "tracejada" or "pontilhada") ||
                !CorValida(conexao.Cor) || conexao.Rotulo?.Length > 120 ||
                conexao.Marcador is not (null or "nenhum" or "seta" or "setaDupla") ||
                (conexao.Espessura is { } espessura && !Dentro(espessura, 1, 12)) ||
                (conexao.Opacidade is { } opacidade && !Dentro(opacidade, 0, 1)) ||
                conexao.Trajeto is not (null or "reto" or "curvo" or "ortogonal" or "suave") ||
                (conexao.PontoTrajeto is { } ponto && (!livre || !CoordenadasValidas(ponto.X, ponto.Y))) ||
                (!livre && (conexao.Trajeto is not null || conexao.Opacidade.HasValue ||
                    conexao.SetaInicial.HasValue || conexao.SetaFinal.HasValue || conexao.Ordem.HasValue)) ||
                conexao.Ordem is < -1000000 or > 1000000)
                throw MapaMentalException.Invalido("O mapa contém uma conexão inválida ou duplicada.");

            if (conexao.Tipo == "ramificacao" &&
                (conexao.OrigemId is not { } origem || conexao.DestinoId is not { } destino ||
                    !hierarquia.Contains(origem) || !hierarquia.Contains(destino) ||
                    destino == documento.NoCentralId || !pais.TryAdd(destino, origem)))
                throw MapaMentalException.Invalido("Cada nó secundário deve ter uma única ramificação de origem.");
        }

        var conectados = new HashSet<Guid>();
        if (documento.NoCentralId is { } raiz) conectados.Add(raiz);
        foreach (var noId in hierarquia)
        {
            var caminho = new HashSet<Guid>();
            var atual = noId;
            while (!conectados.Contains(atual))
            {
                if (!caminho.Add(atual) || !pais.TryGetValue(atual, out atual))
                    throw MapaMentalException.Invalido("As ramificações devem formar uma árvore ligada ao nó central.");
            }
            conectados.UnionWith(caminho);
        }

        return documento;
    }

    public static string Serializar(DocumentoMapaMental documento)
    {
        var json = JsonSerializer.Serialize(documento, Opcoes);
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes)
            throw MapaMentalException.Invalido("O conteúdo serializado excede 256 KiB.");
        return json;
    }

    internal static JsonElement Elemento<T>(T value) => JsonSerializer.SerializeToElement(value, Opcoes);

    public static DocumentoMapaMental Ler(string json) => JsonSerializer.Deserialize<DocumentoMapaMental>(json, Opcoes)!;

    private static bool TipoValido(NoMapaMental no, Guid? central, bool livre) =>
        no.Id == central ? no.Tipo == "central" : no.Tipo == "secundario" ||
            (livre && no.Tipo is "forma" or "texto" or "nota");

    private static bool EstiloValido(string? estilo, bool livre) =>
        estilo is null or "retangular" or "arredondado" or "elipse" || (livre &&
            estilo is "quadrado" or "circulo" or "losango" or "triangulo" or "hexagono" or
                "paralelogramo" or "cilindro" or "documento" or "terminador");

    private static bool AparenciaValida(AparenciaMapaMental? a) => a is null ||
        ((a.EspessuraBorda is not { } borda || Dentro(borda, 0, 12)) &&
            (a.Opacidade is not { } opacidade || Dentro(opacidade, 0, 1)) &&
            (a.Fonte is not { } fonte || Dentro(fonte, 8, 96)) &&
            a.LinhaBorda is null or "continua" or "tracejada" or "pontilhada" &&
            a.Alinhamento is null or "esquerda" or "centro" or "direita");

    private static bool ExtremidadeValida(Guid? id, CoordenadaMapaMental? livre, string? lado,
        HashSet<Guid> nos, bool v2) => id is { } guid
        ? livre is null && nos.Contains(guid) && PontoValido(lado)
        : v2 && lado is null && livre is not null && CoordenadasValidas(livre.X, livre.Y);

    private static bool CoordenadasValidas(double x, double y) =>
        Dentro(x, -100000, 100000) && Dentro(y, -100000, 100000);

    private static bool Dentro(double valor, double min, double max) => valor >= min && valor <= max;
    private static bool CorValida(string? valor) =>
        valor is null || (valor.Length == 7 && valor[0] == '#' && valor.Skip(1).All(Uri.IsHexDigit));
    private static bool PontoValido(string? valor) =>
        valor is null or "topo" or "direita" or "base" or "esquerda";
}
