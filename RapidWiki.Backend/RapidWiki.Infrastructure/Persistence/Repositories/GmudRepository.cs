using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.GetGmuds;
using RapidWiki.Application.Gmuds;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Domain.Enums;
using RapidWiki.Infrastructure.Communication;

namespace RapidWiki.Infrastructure.Persistence.Repositories;

public class GmudRepository : IGmudRepository
{
    private const int PageSize = 8;

    private readonly RapidWikiDbContext _context;

    public GmudRepository(RapidWikiDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Gmud gmud, CancellationToken cancellationToken = default)
    {
        await _context.Gmuds.AddAsync(gmud, cancellationToken);
    }

    public async Task CriarComCatalogosAsync(Gmud gmud, GmudCatalogSelection selecao, CancellationToken ct)
    {
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);
            await AplicarCatalogosAsync(gmud, selecao, ct);
            await AddAsync(gmud, ct);
            await SalvarAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (MySqlException exception) when (BloqueioMySql(exception))
        {
            throw Conflito();
        }
    }

    public Task AplicarCatalogosAsync(Gmud gmud, GmudCatalogSelection selecao, CancellationToken ct) =>
        GmudCatalogRepository.AplicarAsync(_context, gmud, selecao, ct);

    public Task<Gmud?> GetCompletaAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _context.Gmuds
            .Include(g => g.AmbientesSelecionados)
            .Include(g => g.Solicitante)
            .Include(g => g.ResponsavelTecnico)
            .Include(g => g.Aprovador)
            .Include(g => g.Executores).ThenInclude(e => e.Usuario)
            .Include(g => g.Validadores).ThenInclude(v => v.Usuario)
            .Include(g => g.GestoresEnvolvidos).ThenInclude(g => g.Usuario)
            .Include(g => g.Passos).ThenInclude(p => p.ResponsavelUsuario)
            .Include(g => g.Passos).ThenInclude(p => p.ExecutadoPor)
            .Include(g => g.Comunicacoes).ThenInclude(c => c.EnviadaPor)
            .Include(g => g.Historico).ThenInclude(h => h.Usuario)
            .Include(g => g.Ocorrencias).ThenInclude(o => o.Departamento)
            .Include(g => g.Ocorrencias).ThenInclude(o => o.RegistradaPor)
            .Include(g => g.GmudOrigem)
            .Include(g => g.Correcoes)
            .AsSplitQuery()
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
    }

    public async Task<GetGmudsResult> GetPagedAsync(GetGmudsRequest filtro, CancellationToken cancellationToken = default)
    {
        var page = filtro.Page < 1 ? 1 : filtro.Page;

        // A lista de ambientes é gravada como JSON e o Pomelo não traduz Contains nela sem habilitar
        // o suporte a coleções primitivas no contexto inteiro; JSON_CONTAINS filtra só aqui.
        var query = string.IsNullOrWhiteSpace(filtro.Ambiente)
            ? _context.Gmuds.AsNoTracking()
            : _context.Gmuds
                .FromSqlInterpolated($"SELECT * FROM Gmuds WHERE JSON_CONTAINS(AmbientesAfetados, JSON_QUOTE({filtro.Ambiente.Trim()}))")
                .AsNoTracking();

        if (filtro.Status.HasValue)
        {
            query = query.Where(g => g.Status == filtro.Status.Value);
        }

        if (filtro.Tipo.HasValue)
        {
            query = query.Where(g => g.Tipo == filtro.Tipo.Value);
        }

        // Período: janelas previstas que se sobrepõem ao intervalo informado.
        if (filtro.De.HasValue)
        {
            var de = ParaUtc(filtro.De.Value);
            query = query.Where(g => (g.FimPrevisto ?? g.InicioPrevisto) >= de);
        }

        if (filtro.Ate.HasValue)
        {
            var ate = ParaUtc(filtro.Ate.Value);
            query = query.Where(g => g.InicioPrevisto <= ate);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Search))
        {
            var termo = filtro.Search.Trim();
            query = query.Where(g => g.Titulo.Contains(termo) || (g.Codigo != null && g.Codigo.Contains(termo)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(g => g.AtualizadoEm)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(g => new GmudListItemDto
            {
                Id = g.Id,
                Codigo = g.Codigo,
                Titulo = g.Titulo,
                Tipo = g.Tipo,
                Prioridade = g.Prioridade,
                Status = g.Status,
                Risco = g.Risco,
                InicioPrevisto = g.InicioPrevisto,
                FimPrevisto = g.FimPrevisto,
                ImpactaClientes = g.ImpactaClientes,
                QuantidadeClientes = g.QuantidadeClientes,
                AprovacaoPendente = g.Tipo == TipoGmud.Emergencial
                    && g.AprovadorId == null
                    && (g.Status == StatusGmud.EmExecucao || g.Status == StatusGmud.ValidacaoExecucao),
                Solicitante = new UsuarioResumoDto(g.Solicitante.Id, g.Solicitante.Nome),
                ResponsavelTecnico = g.ResponsavelTecnico == null
                    ? null
                    : new UsuarioResumoDto(g.ResponsavelTecnico.Id, g.ResponsavelTecnico.Nome),
                AmbientesAfetados = g.AmbientesAfetados,
                QuantidadeOcorrencias = g.Ocorrencias.Count,
                AtualizadoEm = g.AtualizadoEm
            })
            .ToListAsync(cancellationToken);

        return new GetGmudsResult
        {
            Items = items,
            Page = page,
            PageSize = PageSize,
            TotalItems = totalItems
        };
    }

    public async Task SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Conflito();
        }
        catch (DbUpdateException exception) when (BloqueioMySql(exception.InnerException))
        {
            throw Conflito();
        }
    }

    public async Task<Guid> ConfirmarTransicaoAsync(
        Guid id, Func<Gmud, Task> transicao, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            // As decisões seguintes leem as respostas confirmadas por quem obteve o bloqueio primeiro.
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT Id FROM Gmuds WHERE Id = {id} FOR UPDATE", cancellationToken);
            var gmud = await GetCompletaAsync(id, cancellationToken) ?? throw new GmudNaoEncontradaException();

            var change = new GmudNotificationChange(gmud);
            var previousStatus = gmud.Status;
            await transicao(gmud);
            await GmudNotificationPublisher.StageAsync(_context, gmud, change,
                previousStatus == StatusGmud.Rascunho && gmud.Status == StatusGmud.EmValidacao, cancellationToken);
            await SalvarAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return gmud.Id;
        }
        catch (MySqlException exception) when (BloqueioMySql(exception))
        {
            throw Conflito();
        }
    }

    public async Task<long> ReservarNumeroAsync(int ano, CancellationToken cancellationToken)
    {
        if (_context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A numeração da GMUD exige uma transação ativa.");

        await _context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO GmudSequencias (Ano, UltimoNumero) VALUES ({ano}, 1)
            ON DUPLICATE KEY UPDATE UltimoNumero = UltimoNumero + 1
            """, cancellationToken);

        return await _context.Database
            .SqlQuery<long>($"SELECT UltimoNumero AS Value FROM GmudSequencias WHERE Ano = {ano}")
            .SingleAsync(cancellationToken);
    }

    private static bool BloqueioMySql(Exception? exception) =>
        exception is MySqlException { ErrorCode: MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout };

    private static ConflictException Conflito() =>
        new("A GMUD foi alterada por outra operação. Atualize a página e tente novamente.");

    public async Task<bool> ExisteComDepartamentoAsync(Guid departamentoId, CancellationToken cancellationToken = default)
    {
        return await _context.Set<GmudOcorrencia>().AnyAsync(o => o.DepartamentoId == departamentoId, cancellationToken);
    }

    public void Delete(Gmud gmud)
    {
        _context.Gmuds.Remove(gmud);
    }

    private static DateTime ParaUtc(DateTime data) => data.Kind switch
    {
        DateTimeKind.Local => data.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(data, DateTimeKind.Utc),
        _ => data
    };
}
