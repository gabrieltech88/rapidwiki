using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.MapasMentais;

namespace RapidWiki.Api.Collaboration;

[Authorize(Permissions.MapasMentais.Colaborar)]
public sealed class MindMapHub(ISender sender, MindMapRooms rooms, RoleAccess access) : Hub
{
    [Authorize(Permissions.MapasMentais.Colaborar)]
    public async Task<SessaoColaborativa> Join(Guid mapaId, Guid revisaoId)
    {
        if (!Guid.TryParse(Context.UserIdentifier, out var usuario) || mapaId == Guid.Empty || revisaoId == Guid.Empty)
            throw new HubException("acesso");
        using var gate = await rooms.EntrarAsync(mapaId, Context.ConnectionAborted);
        rooms.Sair(Context.ConnectionId);
        var state = await Seguro(() => sender.Send(new ConsultarSessaoColaborativa(usuario, mapaId, revisaoId), Context.ConnectionAborted));
        if (!rooms.Registrar(new MembroMapa(Context.ConnectionId, usuario, mapaId, revisaoId, state.Nome, DateTime.UtcNow, Context.User!)))
            throw new HubException("limite");
        return state;
    }

    [Authorize(Permissions.MapasMentais.Colaborar)]
    public Task<SessaoColaborativa> Snapshot() => Consultar(Membro());

    [Authorize(Permissions.MapasMentais.Colaborar)]
    public async Task<EventoColaborativo?> Apply(OperacaoColaborativa operacao)
    {
        var inicial = Membro();
        using var gate = await rooms.EntrarAsync(inicial.Mapa, Context.ConnectionAborted);
        var membro = Membro();
        if (operacao?.Alteracoes is not { Count: >= 1 and <= 1202 } || operacao.Alteracoes.Any(a => a is null))
            throw new HubException("invalido");

        var bloqueados = rooms.Ativos(membro.Mapa, membro.Revisao)
            .Where(m => m.Conexao != membro.Conexao && m.BloqueioAte > DateTime.UtcNow)
            .Select(m => m.Bloqueio!.Value).ToHashSet();

        var op = await Seguro(() => sender.Send(new AplicarOperacaoColaborativa(membro.Usuario, membro.Mapa,
            membro.Revisao, operacao, bloqueados), Context.ConnectionAborted));
        if (op.Duplicada) return null; // The client reconciles with a fresh authorized snapshot.

        EventoColaborativo? resposta = null;
        foreach (var destino in rooms.Ativos(membro.Mapa, membro.Revisao))
        {
            try
            {
                if (!await access.Allows(destino.Principal, Permissions.MapasMentais.Colaborar, CancellationToken.None))
                {
                    rooms.Sair(destino.Conexao);
                    await Clients.Client(destino.Conexao).SendAsync("Closed", "acesso");
                    continue;
                }

                var evento = await sender.Send(new ProjetarAlteracaoColaborativa(destino.Usuario, destino.Mapa,
                    destino.Revisao, op.Id, op.VersaoAnterior, operacao.Alteracoes), CancellationToken.None);
                if (destino.Conexao == Context.ConnectionId) resposta = evento;
                else await Clients.Client(destino.Conexao).SendAsync("Applied", evento);
            }
            catch (MapaMentalException)
            {
                rooms.Sair(destino.Conexao);
                await Clients.Client(destino.Conexao).SendAsync("Closed", "acesso");
            }
        }
        return resposta;
    }

    [Authorize(Permissions.MapasMentais.Colaborar)]
    public async Task<object> Pulse(PresencaMapa presenca)
    {
        var membro = Membro();
        var agora = DateTime.UtcNow;
        if (membro.Presenca is not null && membro.Ate - agora > TimeSpan.FromMilliseconds(14800))
            throw new HubException("limite");
        if (presenca is null || presenca.Selecionados is not { Length: <= 300 } ||
            presenca.Previa is not { Length: <= 300 } ||
            (presenca.Cursor is { } cursor && !PontoValido(cursor.X, cursor.Y, 200000)) ||
            presenca.Previa.Any(p => p is null || !PontoValido(p.X, p.Y, 100000) ||
                p.Largura is < 16 or > 4096 || p.Altura is < 16 or > 4096))
            throw new HubException("invalido");

        var state = await Consultar(membro);
        var ids = state.Dados.Conteudo.Nos.Select(n => n.Id)
            .Concat(state.Dados.Conteudo.Conexoes.Select(c => c.Id)).ToHashSet();
        rooms.Renovar(membro, presenca with
        {
            Selecionados = presenca.Selecionados.Where(ids.Contains).Distinct().ToArray(),
            Previa = presenca.Previa.Where(p => ids.Contains(p.Id)).ToArray(),
        });

        var participantes = rooms.Ativos(membro.Mapa, membro.Revisao).Select(m =>
            new ParticipanteMapa(m.Conexao, m.Nome, m.Presenca?.Cursor, m.Presenca?.Selecionados ?? [],
                m.Presenca?.Pendente ?? false, m.Presenca?.Previa ?? [], m.BloqueioAte > agora ? m.Bloqueio : null));
        return new { state.Versao, participantes, self = membro.Conexao,
            salaPendente = rooms.TemTrabalhoPendente(membro.Mapa, membro.Conexao),
            vinculosVisiveis = state.Dados.Conteudo.Nos.Where(n => n.ProcedimentoId.HasValue).Select(n => n.Id) };
    }

    [Authorize(Permissions.MapasMentais.Colaborar)]
    public async Task<bool> Lease(Guid id)
    {
        var inicial = Membro();
        using var gate = await rooms.EntrarAsync(inicial.Mapa, Context.ConnectionAborted);
        var membro = Membro();
        var state = await Consultar(membro);
        if (!state.Dados.Conteudo.Nos.Any(n => n.Id == id) && !state.Dados.Conteudo.Conexoes.Any(e => e.Id == id))
            return false;
        return rooms.Bloquear(membro, id);
    }

    [Authorize(Permissions.MapasMentais.Colaborar)]
    public Task Release(Guid id)
    {
        rooms.Liberar(Membro(), id);
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        rooms.Sair(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    private MembroMapa Membro() => rooms.Obter(Context.ConnectionId) ?? throw new HubException("sessao");

    private async Task<SessaoColaborativa> Consultar(MembroMapa membro)
    {
        try
        {
            return await Seguro(() => sender.Send(new ConsultarSessaoColaborativa(membro.Usuario, membro.Mapa, membro.Revisao),
                Context.ConnectionAborted));
        }
        catch (HubException)
        {
            rooms.Sair(membro.Conexao);
            throw;
        }
    }

    private static async Task<T> Seguro<T>(Func<Task<T>> execute)
    {
        try { return await execute(); }
        catch (MapaMentalException erro)
        {
            throw new HubException(erro.Falha switch
            {
                FalhaMapaMental.Invalido => "invalido",
                FalhaMapaMental.Conflito => "conflito",
                FalhaMapaMental.Bloqueado => "bloqueado",
                _ => "acesso",
            });
        }
    }

    private static bool PontoValido(double x, double y, int limite) =>
        double.IsFinite(x) && double.IsFinite(y) && Math.Abs(x) <= limite && Math.Abs(y) <= limite;
}
