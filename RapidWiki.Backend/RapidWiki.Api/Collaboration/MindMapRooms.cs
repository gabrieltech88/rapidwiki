using System.Security.Claims;
using System.Collections.Concurrent;

namespace RapidWiki.Api.Collaboration;

public sealed record CursorMapa(double X, double Y);
public sealed record PreviaMapa(Guid Id, double X, double Y, double Largura, double Altura);
public sealed record PresencaMapa(CursorMapa? Cursor, Guid[] Selecionados, bool Pendente, PreviaMapa[] Previa);
public sealed record ParticipanteMapa(string Conexao, string Nome, CursorMapa? Cursor,
    Guid[] Selecionados, bool Pendente, PreviaMapa[] Previa, Guid? Bloqueio);

public sealed record MembroMapa(string Conexao, Guid Usuario, Guid Mapa, Guid Revisao, string Nome, DateTime Ate, ClaimsPrincipal Principal,
    PresencaMapa? Presenca = null, Guid? Bloqueio = null, DateTime? BloqueioAte = null);

public sealed class MindMapRooms
{
    private readonly ConcurrentDictionary<string, MembroMapa> _membros = new();
    private readonly SemaphoreSlim[] _barreiras = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1)).ToArray();
    private static readonly TimeSpan Validade = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan ValidadeBloqueio = TimeSpan.FromSeconds(8);

    public async Task<IDisposable> EntrarAsync(Guid mapa, CancellationToken ct)
    {
        var barreira = _barreiras[(int)((uint)mapa.GetHashCode() % (uint)_barreiras.Length)];
        await barreira.WaitAsync(ct);
        return new Barreira(barreira);
    }

    public MembroMapa? Obter(string conexao)
    {
        if (!_membros.TryGetValue(conexao, out var membro)) return null;
        if (membro.Ate >= DateTime.UtcNow) return membro;
        _membros.TryRemove(new KeyValuePair<string, MembroMapa>(conexao, membro));
        return null;
    }

    public MembroMapa[] Ativos(Guid mapa, Guid? revisao = null) =>
        _membros.Values.Where(m => m.Mapa == mapa && (revisao is null || m.Revisao == revisao))
            .Select(m => Obter(m.Conexao)).OfType<MembroMapa>().ToArray();

    public bool Registrar(MembroMapa membro)
    {
        foreach (var conexao in _membros.Keys) _ = Obter(conexao);
        return _membros.Count < 256 && Ativos(membro.Mapa, membro.Revisao).Length < 12 &&
            _membros.Values.Count(m => m.Usuario == membro.Usuario) < 4 &&
            _membros.TryAdd(membro.Conexao, membro with { Ate = DateTime.UtcNow + Validade });
    }

    public void Renovar(MembroMapa membro, PresencaMapa presenca) =>
        _membros.TryUpdate(membro.Conexao, membro with { Ate = DateTime.UtcNow + Validade, Presenca = presenca }, membro);

    public bool Bloquear(MembroMapa membro, Guid id)
    {
        if (Ativos(membro.Mapa, membro.Revisao).Any(m => m.Conexao != membro.Conexao &&
            m.Bloqueio == id && m.BloqueioAte > DateTime.UtcNow)) return false;
        return _membros.TryUpdate(membro.Conexao, membro with
        {
            Bloqueio = id, BloqueioAte = DateTime.UtcNow + ValidadeBloqueio
        }, membro);
    }

    public void Liberar(MembroMapa membro, Guid id)
    {
        if (membro.Bloqueio != id) return;
        _membros.TryUpdate(membro.Conexao, membro with { Bloqueio = null, BloqueioAte = null }, membro);
    }

    public bool TemTrabalhoPendente(Guid mapa, string? conexao) =>
        Ativos(mapa).Any(m => m.Conexao != conexao &&
            (m.Presenca?.Pendente == true || m.Presenca?.Previa.Length > 0 || m.BloqueioAte > DateTime.UtcNow));

    public void Sair(string conexao) => _membros.TryRemove(conexao, out _);

    public MembroMapa[] Encerrar(Guid mapa)
    {
        var membros = Ativos(mapa);
        foreach (var membro in membros) Sair(membro.Conexao);
        return membros;
    }

    private sealed class Barreira(SemaphoreSlim semaforo) : IDisposable
    {
        public void Dispose() => semaforo.Release();
    }
}
