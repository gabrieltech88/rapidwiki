using MediatR;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.CreateUsuario
{
    public class CreateUsuarioRequest : IRequest<CreateUsuarioResult>
    {
        public const int TelefoneTamanhoMaximo = 30;

        required public string Nome { get; set; }
        required public string Password { get; set; }
        required public string Email { get; set; }

        /// <summary>
        /// Contato opcional, em texto livre (fixo, celular ou ramal). Preenche a comunicação da GMUD.
        /// </summary>
        public string? Telefone { get; set; }
        public IEnumerable<Guid> DepartamentoIds { get; set; } = [];
        required public string Role { get; set; }

        /// <summary>
        /// Gerente da empresa: aprova GMUD emergencial.
        /// </summary>
        public bool Gerente { get; set; }

    }
}