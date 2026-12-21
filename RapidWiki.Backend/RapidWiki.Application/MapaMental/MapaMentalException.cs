namespace RapidWiki.Application.MapasMentais;

public enum FalhaMapaMental { Invalido, Proibido, NaoEncontrado, Conflito, Bloqueado, SalaPendente }

public sealed class MapaMentalException(FalhaMapaMental falha, string mensagem) : Exception(mensagem)
{
    public FalhaMapaMental Falha { get; } = falha;

    public static MapaMentalException Invalido(string mensagem) => new(FalhaMapaMental.Invalido, mensagem);
    public static MapaMentalException Proibido() => new(FalhaMapaMental.Proibido,
        "Você não possui acesso a todos os departamentos necessários para esta operação.");
    public static MapaMentalException NaoEncontrado() => new(FalhaMapaMental.NaoEncontrado,
        "Mapa mental não encontrado.");
    public static MapaMentalException Conflito() => new(FalhaMapaMental.Conflito,
        "O mapa ou a revisão mudou. Consulte o estado atual antes de tentar novamente.");
}
