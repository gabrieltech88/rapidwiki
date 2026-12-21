using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Persistence.Repositories;
using RapidWiki.Domain.Enums;

namespace RapidWiki.Infrastructure.Avisos;

internal sealed partial class AvisoRepository(RapidWikiDbContext db, ICommunicationOutbox outbox,
    IEnumerable<ICommunicationResourceAccess> politicas, TimeProvider clock) : IAvisoRepository
{
    private const int TamanhoPagina = 20;
    private DbSet<Aviso> Avisos => db.Set<Aviso>();
    private DateTime Agora => clock.GetUtcNow().UtcDateTime;

    public async Task<PaginaAvisos> ListarAsync(ContentAccess acesso, ConsultaAvisos consulta, bool podeGerenciar, CancellationToken ct)
    {
        var escopo = await EscopoAsync(acesso, ct);
        var gerenciaveis = podeGerenciar ? Gerenciaveis(acesso, escopo) : Avisos.Where(item => false);
        var query = ComProcedimentoAcessivel(consulta.Aba == AbaAvisos.Gerenciar
            ? gerenciaveis : Visiveis(acesso), acesso);
        var limite = Agora.AddDays(-60);
        if (consulta.Aba == AbaAvisos.Recentes)
            query = query.Where(item => item.Fixado || item.PublicadoEm >= limite);
        if (consulta.Aba == AbaAvisos.Pendentes)
            query = PendentesDeCiencia(query, acesso.Id);

        var categorias = await db.CategoriasAvisos.Where(opcao => query.Any(item => item.CategoriaId == opcao.Id))
            .OrderBy(opcao => opcao.Nome).Select(opcao => new OpcaoAviso(opcao.Id, opcao.Nome)).ToListAsync(ct);

        if (consulta.Busca?.Trim() is { Length: > 0 } busca)
            query = query.Where(item => item.Titulo.Contains(busca) || item.Conteudo.Contains(busca));
        if (consulta.CategoriaId is { } categoria)
            query = query.Where(item => item.CategoriaId == categoria);
        if (consulta.Prioridade is { } prioridade)
            query = query.Where(item => item.Prioridade == prioridade);

        var pagina = query.OrderByDescending(item => item.Fixado)
            .ThenByDescending(item => item.PublicadoEm ?? item.CriadoEm).ThenBy(item => item.Id)
            .Skip((consulta.Pagina - 1) * TamanhoPagina).Take(TamanhoPagina + 1);
        var linhas = await Projetar(pagina, gerenciaveis, acesso, escopo).ToListAsync(ct);
        return new(linhas.Take(TamanhoPagina).Select(linha => Resumo(linha, acesso, escopo)).ToArray(),
            linhas.Count > TamanhoPagina, categorias);
    }

    public async Task<AvisoDetalhe?> ObterAsync(ContentAccess acesso, Guid id, bool podeGerenciar, CancellationToken ct,
        bool podeConsultarIndicadores = false)
    {
        var escopo = await EscopoAsync(acesso, ct);
        var gerenciaveis = podeGerenciar ? Gerenciaveis(acesso, escopo) : Avisos.Where(item => false);
        var query = ComProcedimentoAcessivel(Avisos, acesso).Where(item => item.Id == id &&
            (Visiveis(acesso).Any(visivel => visivel.Id == item.Id) ||
             gerenciaveis.Any(gerenciavel => gerenciavel.Id == item.Id) ||
             item.PublicadoEm != null && item.AutorId == acesso.Id));
        var linha = await Projetar(query, gerenciaveis, acesso, escopo).SingleOrDefaultAsync(ct);

        if (linha is null)
            return null;

        var item = linha.Item;
        var path = await RecursoPathAsync(acesso.Id, item.RecursoTipo, item.RecursoId, ct);
        var edicao = linha.Gerenciavel && !item.Automatico ? new AvisoInput(item.Titulo, item.Conteudo, item.CategoriaId, item.Prioridade,
            Publico(item), path is null ? null : item.RecursoTipo, path is null ? null : item.RecursoId,
            Utc(item.AgendadoPara) is { } agendamento ? new DateTimeOffset(agendamento) : null,
            item.RequerCiencia, item.PublicadoEm.HasValue ? item.VersaoAtual : null) : null;
        return new(Resumo(linha, acesso, escopo), item.Conteudo, path, edicao, linha.Destinatario,
            item.PublicadoEm.HasValue && (item.AutorId == acesso.Id || linha.Gerenciavel && podeConsultarIndicadores));
    }

    public async Task<OpcoesAviso> OpcoesAsync(CancellationToken ct) => new(
        await db.CategoriasAvisos.Where(item => item.Ativa && item.Id != AvisoAutomatico.CategoriaId).OrderBy(item => item.Nome)
            .Select(item => new OpcaoAviso(item.Id, item.Nome)).ToArrayAsync(ct),
        await db.Departamentos.OrderBy(item => item.Nome).Select(item => new OpcaoAviso(item.Id, item.Nome)).ToArrayAsync(ct),
        await db.Roles.OrderBy(item => item.Name).Select(item => new OpcaoAviso(item.Id, item.Name!)).ToArrayAsync(ct),
        await Ativos().OrderBy(item => item.Nome).ThenBy(item => item.Id)
            .Select(item => new PessoaAviso(item.Id, item.Nome, item.Departamentos.Select(dep => dep.Id).ToArray(),
                db.UserRoles.Where(role => role.UserId == item.Id).Select(role => role.RoleId).ToArray()))
            .ToArrayAsync(ct));

    public async Task<Guid?> SalvarAsync(ContentAccess acesso, Guid? id, AvisoInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var agora = Agora;
        var aviso = id.HasValue
            ? await BloquearAsync(id.Value, ct)
            : new Aviso { AutorId = acesso.Id, NivelAutor = acesso.Nivel, CriadoEm = agora };
        if (aviso is null || aviso.Automatico || id.HasValue && !await PodeGerenciarAsync(acesso, aviso.Id, ct))
            return null;

        var mudouConteudo = input.Titulo != aviso.Titulo || input.Conteudo != aviso.Conteudo ||
            input.Prioridade != aviso.Prioridade;
        if (aviso.PublicadoEm.HasValue && (mudouConteudo || input.Versao.HasValue) && input.Versao != aviso.VersaoAtual)
            throw new ConflictException("O aviso tem outra versão. Abra a versão atual antes de salvar.");

        if (input.RecursoId.HasValue &&
            await RecursoPathAsync(acesso.Id, input.RecursoTipo, input.RecursoId, ct) is null)
            throw new AvisoInvalidoException("O recurso relacionado está indisponível para sua conta.");

        if (aviso.PublicadoEm is null)
        {
            if (aviso.CategoriaId != input.CategoriaId || input.AgendadoPara.HasValue)
                await CategoriaAtivaAsync(input.CategoriaId, ct);

            var publico = Normalizar(input.Publico);
            if (publico.Departamentos.Length != await db.Departamentos.CountAsync(dep => publico.Departamentos.Contains(dep.Id), ct) ||
                publico.Cargos.Length != await db.Roles.CountAsync(cargo => publico.Cargos.Contains(cargo.Id), ct))
                throw new AvisoInvalidoException("Atualize os departamentos ou cargos selecionados.");

            aviso.CategoriaId = input.CategoriaId;
            aviso.CienciaManual = !aviso.Automatico && input.RequerCiencia;
            aviso.Geral = publico.Geral;
            aviso.FiltrosPublico = JsonSerializer.Serialize(publico);
            aviso.Agendar(input.AgendadoPara?.UtcDateTime);
            aviso.Titulo = input.Titulo;
            aviso.Conteudo = input.Conteudo;
            aviso.Prioridade = input.Prioridade;
        }
        else if (input.AgendadoPara.HasValue || input.CategoriaId != aviso.CategoriaId ||
            input.RequerCiencia != aviso.RequerCiencia || !MesmoPublico(Publico(aviso), Normalizar(input.Publico)))
        {
            throw new ConflictException("A categoria, o público e a exigência de ciência de um aviso publicado são definitivos.");
        }
        else if (mudouConteudo)
        {
            aviso.Revisar(acesso.Id, agora, input.Titulo, input.Conteudo, input.Prioridade);
            var destinatarios = await db.Set<DestinatarioAviso>().Where(dest => dest.AvisoId == aviso.Id)
                .Select(dest => dest.UsuarioId).ToArrayAsync(ct);
            outbox.EnqueueInternal(new(AvisoRevisaoNotificationAccess.Revisao, aviso.Id),
                new("Aviso atualizado no mural", "Acesse o mural para ler a nova versão do comunicado."), destinatarios);
        }

        if (input.RecursoId.HasValue || aviso.RecursoId is null ||
            await RecursoPathAsync(acesso.Id, aviso.RecursoTipo, aviso.RecursoId, ct) is not null)
        {
            aviso.RecursoTipo = input.RecursoTipo;
            aviso.RecursoId = input.RecursoId;
        }
        if (!id.HasValue)
            Avisos.Add(aviso);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return aviso.Id;
    }

    public async Task<bool> PublicarAsync(ContentAccess acesso, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var aviso = await BloquearAsync(id, ct);
        if (aviso is null || !await PodeGerenciarAsync(acesso, aviso.Id, ct))
            return false;

        if (aviso.PublicadoEm is null)
        {
            await PrepararPublicacaoAsync(aviso, Agora, ct);
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return true;
    }

    internal Task<List<Guid>> PendentesAsync(CancellationToken ct)
    {
        var agora = Agora;
        return Avisos.Where(item => item.AgendadoPara <= agora && item.PublicadoEm == null)
            .OrderBy(item => item.AgendadoPara).Take(50).Select(item => item.Id).ToListAsync(ct);
    }

    internal async Task PublicarAgendadoAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var aviso = await BloquearAsync(id, ct);
        var agora = Agora;
        if (aviso?.AgendadoPara is not { } agendamento || agendamento > agora || aviso.PublicadoEm.HasValue)
            return;
        try
        {
            await PrepararPublicacaoAsync(aviso, agora, ct);
        }
        catch (AvisoInvalidoException erro)
        {
            aviso.RegistrarFalha(erro.Message);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> FixarAsync(ContentAccess acesso, Guid id, bool fixado, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var aviso = await BloquearAsync(id, ct);
        if (aviso is null)
            return false;

        var visivel = await Visiveis(acesso).AnyAsync(item => item.Id == id, ct);
        if (!visivel && !await PodeGerenciarAsync(acesso, id, ct))
            return false;
        var escopo = await EscopoAsync(acesso, ct);
        if (!EscopoFixacao(aviso, acesso, escopo) ||
            fixado && !aviso.Geral && await DestinatariosForaDoEscopo(escopo).AnyAsync(dest => dest.AvisoId == id, ct))
            throw new UnauthorizedAccessException("Você não pode fixar este aviso.");

        aviso.Fixado = fixado;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> ExcluirAsync(ContentAccess acesso, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var aviso = await BloquearAsync(id, ct);
        if (aviso is null || !await PodeGerenciarAsync(acesso, id, ct))
            return false;
        if (aviso.PublicadoEm.HasValue)
            throw new ConflictException("Avisos publicados permanecem no histórico e não podem ser excluídos.");

        Avisos.Remove(aviso);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private IQueryable<Aviso> ComProcedimentoAcessivel(IQueryable<Aviso> avisos, ContentAccess acesso)
    {
        var procedimentos = db.Procedimentos.Visiveis(acesso).Where(p => p.Status == StatusProcedimento.Publicado);
        var podeConsultar = from conta in db.Users
                            join vinculo in db.UserRoles on conta.Id equals vinculo.UserId
                            join claim in db.RoleClaims on vinculo.RoleId equals claim.RoleId
                            where conta.Id == acesso.Id && conta.EmailConfirmed &&
                                claim.ClaimType == Permissions.Claim && claim.ClaimValue == Permissions.Procedimentos.Consultar
                            select conta.Id;
        return avisos.Where(item => !item.Automatico || item.RecursoTipo != RecursoAviso.Procedimento ||
            podeConsultar.Any() && procedimentos.Any(p => p.Id == item.RecursoId));
    }

    private IQueryable<Aviso> Visiveis(ContentAccess acesso) =>
        Avisos.Where(item => item.PublicadoEm != null &&
            (acesso.Global || item.Destinatarios.Any(dest => dest.UsuarioId == acesso.Id)));

    private IQueryable<Aviso> Gerenciaveis(ContentAccess acesso, Guid[] escopo)
    {
        if (acesso.Global)
            return Avisos;
        return Avisos.Where(item => acesso.PodeEditar && !item.Geral && (item.AutorId == acesso.Id ||
            acesso.Nivel == ContentAccess.Gestor && item.NivelAutor == ContentAccess.Editor &&
            db.Usuarios.Any(autor => autor.Id == item.AutorId &&
                autor.Departamentos.Any(dep => escopo.Contains(dep.Id)))));
    }

    private async Task<bool> PodeGerenciarAsync(ContentAccess acesso, Guid id, CancellationToken ct) =>
        await Gerenciaveis(acesso, await EscopoAsync(acesso, ct)).AnyAsync(item => item.Id == id, ct);

    private Task<Guid[]> EscopoAsync(ContentAccess acesso, CancellationToken ct) =>
        acesso.Nivel == ContentAccess.Gestor
            ? db.Usuarios.Where(item => item.Id == acesso.Id)
                .SelectMany(item => item.Departamentos.Select(dep => dep.Id)).ToArrayAsync(ct)
            : Task.FromResult(Array.Empty<Guid>());

    private static bool EscopoFixacao(Aviso aviso, ContentAccess acesso, Guid[] escopo)
    {
        if (!aviso.PublicadoEm.HasValue)
            return false;
        if (aviso.Geral)
            return acesso.Global;
        if (acesso.Nivel != ContentAccess.Gestor)
            return false;
        var departamentos = Publico(aviso).Departamentos;
        return departamentos.Length > 0 && !departamentos.Except(escopo).Any();
    }

    private IQueryable<DestinatarioAviso> DestinatariosForaDoEscopo(Guid[] escopo) =>
        db.Set<DestinatarioAviso>().Where(dest =>
            db.Usuarios.Any(usuario => usuario.Id == dest.UsuarioId &&
                !usuario.Departamentos.Any(dep => escopo.Contains(dep.Id)) &&
                !db.UserRoles.Any(vinculo => vinculo.UserId == usuario.Id &&
                    db.Roles.Any(role => role.Id == vinculo.RoleId && role.NormalizedName == "ADMIN"))));

    private IQueryable<Linha> Projetar(IQueryable<Aviso> avisos, IQueryable<Aviso> gerenciaveis,
        ContentAccess acesso, Guid[] escopo)
    {
        var foraDoEscopo = DestinatariosForaDoEscopo(escopo);
        var pendentes = PendentesDeCiencia(Avisos, acesso.Id);
        return avisos.AsNoTracking().Select(item => new Linha(item, item.Categoria.Nome,
            db.Usuarios.Where(usuario => usuario.Id == item.AutorId).Select(usuario => usuario.Nome).FirstOrDefault(),
            gerenciaveis.Any(gerenciavel => gerenciavel.Id == item.Id),
            acesso.Nivel == ContentAccess.Gestor && !item.Fixado && !item.Geral &&
                foraDoEscopo.Any(dest => dest.AvisoId == item.Id),
            item.Destinatarios.Any(dest => dest.UsuarioId == acesso.Id),
            pendentes.Any(pendente => pendente.Id == item.Id)));
    }

    private static AvisoResumo Resumo(Linha linha, ContentAccess acesso, Guid[] escopo)
    {
        var item = linha.Item;
        return new(item.Id, item.Titulo, item.CategoriaId, item.CategoriaPublicada ?? linha.Categoria,
            item.Prioridade, linha.Autor ?? "Conta removida", Utc(item.CriadoEm)!.Value, Utc(item.PublicadoEm),
            Utc(item.AgendadoPara), item.Geral, item.Fixado, linha.Gerenciavel,
            !linha.TemDestinatarioForaDoEscopo && EscopoFixacao(item, acesso, escopo), item.FalhaAgendamento,
            item.VersaoAtual, item.RequerCiencia, linha.CienciaPendente);
    }

    private async Task<Aviso?> BloquearAsync(Guid id, CancellationToken ct) =>
        (await Avisos.FromSqlInterpolated($"SELECT * FROM Avisos WHERE Id = {id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();

    private async Task<CategoriaAviso> CategoriaAtivaAsync(Guid id, CancellationToken ct)
    {
        var categorias = await db.CategoriasAvisos
            .FromSqlInterpolated($"SELECT * FROM CategoriasAvisos WHERE Id = {id} FOR SHARE").AsNoTracking().ToListAsync(ct);
        return id != AvisoAutomatico.CategoriaId && categorias.SingleOrDefault() is { Ativa: true } categoria
            ? categoria : throw new AvisoInvalidoException("Selecione uma categoria ativa para publicar ou agendar.");
    }

    private IQueryable<Usuario> Ativos() =>
        db.Usuarios.Where(usuario => db.Users.Any(conta => conta.Id == usuario.Id && conta.EmailConfirmed));

    private async Task PrepararPublicacaoAsync(Aviso aviso, DateTime agora, CancellationToken ct)
    {
        var categoria = await CategoriaAtivaAsync(aviso.CategoriaId, ct);
        var publico = Publico(aviso);
        var ativos = Ativos();
        var filtrados = ativos.Where(usuario => publico.Geral ||
            (publico.Departamentos.Length > 0 || publico.Cargos.Length > 0) &&
            (publico.Departamentos.Length == 0 || usuario.Departamentos.Any(dep => publico.Departamentos.Contains(dep.Id))) &&
            (publico.Cargos.Length == 0 || db.UserRoles.Any(role =>
                role.UserId == usuario.Id && publico.Cargos.Contains(role.RoleId))));
        var porFiltro = await filtrados.Select(usuario => usuario.Id).ToArrayAsync(ct);
        var inclusoesAtivas = await ativos.Where(usuario => publico.Incluidos.Contains(usuario.Id))
            .Select(usuario => usuario.Id).ToArrayAsync(ct);
        var destinatarios = publico.Resolver(porFiltro, inclusoesAtivas).ToArray();
        if (destinatarios.Length == 0)
            throw new AvisoInvalidoException("O aviso precisa ter pelo menos um destinatário ativo.");

        var admins = await (from usuario in ativos
                            join vinculo in db.UserRoles on usuario.Id equals vinculo.UserId
                            join role in db.Roles on vinculo.RoleId equals role.Id
                            where role.NormalizedName == "ADMIN"
                            select usuario.Id).ToArrayAsync(ct);
        aviso.Publicar(agora, categoria.Nome, destinatarios);
        outbox.EnqueueInternal(new(AvisoNotificationAccess.Kind, aviso.Id),
            new("Novo aviso no mural", "Acesse o mural para ler o comunicado."), destinatarios.Concat(admins));
    }

    private async Task<string?> RecursoPathAsync(Guid usuarioId, RecursoAviso? tipo, Guid? id, CancellationToken ct)
    {
        var kind = tipo switch
        {
            RecursoAviso.Procedimento => ProcedimentoComunicacao.Publicacao,
            RecursoAviso.Gmud => GmudCommunication.NotificationKind,
            RecursoAviso.MapaMental => RecursoPublicadoAccess.Mapa,
            RecursoAviso.Arquivo => RecursoPublicadoAccess.Arquivo,
            _ => null
        };
        if (id is not { } recursoId || kind is null)
            return null;
        var politica = politicas.FirstOrDefault(item => item.ResourceKind == kind);
        return politica is not null && await politica.CanReadAsync(usuarioId, recursoId, ct)
            ? politica.GetNotificationPath(recursoId) : null;
    }

    private static PublicoAviso Publico(Aviso aviso) => JsonSerializer.Deserialize<PublicoAviso>(aviso.FiltrosPublico)!;

    private static PublicoAviso Normalizar(PublicoAviso publico) => publico with
    {
        Departamentos = publico.Geral ? [] : publico.Departamentos.Distinct().Order().ToArray(),
        Cargos = publico.Geral ? [] : publico.Cargos.Distinct().Order().ToArray(),
        Incluidos = publico.Geral ? [] : publico.Incluidos.Except(publico.Excluidos).Order().ToArray(),
        Excluidos = publico.Geral ? [] : publico.Excluidos.Distinct().Order().ToArray()
    };

    private static bool MesmoPublico(PublicoAviso atual, PublicoAviso novo) =>
        atual.Geral == novo.Geral && atual.Departamentos.SequenceEqual(novo.Departamentos) &&
        atual.Cargos.SequenceEqual(novo.Cargos) && atual.Incluidos.SequenceEqual(novo.Incluidos) &&
        atual.Excluidos.SequenceEqual(novo.Excluidos);

    private static DateTime? Utc(DateTime? data) =>
        data.HasValue ? DateTime.SpecifyKind(data.Value, DateTimeKind.Utc) : null;

    private sealed record Linha(Aviso Item, string Categoria, string? Autor, bool Gerenciavel, bool TemDestinatarioForaDoEscopo,
        bool Destinatario, bool CienciaPendente);
}
