using System.ComponentModel.DataAnnotations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.GetUsuarios;
using RapidWiki.Application.UpdateUsuario;
using RapidWiki.Application.UpdateUsuarioStatus;


namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/auth")]
public class UsuarioController : ControllerBase
{
    private readonly ISender _sender;
    private readonly ILogger<UsuarioController> _logger;

    public UsuarioController(ISender sender, ILogger<UsuarioController> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    [Authorize(Permissions.Administracao.CriarUsuario)]
    [HttpPost("create_user")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUsuarioRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Nome))
            ModelState.AddModelError("nome", "Informe o nome do usuário.");
        if (string.IsNullOrWhiteSpace(request.Email) || !new EmailAddressAttribute().IsValid(request.Email))
            ModelState.AddModelError("email", "Informe um e-mail válido.");
        else if (request.Email.Length > 256)
            ModelState.AddModelError("email", "Informe um e-mail com até 256 caracteres.");
        if (request.Telefone?.Trim().Length > CreateUsuarioRequest.TelefoneTamanhoMaximo)
            ModelState.AddModelError("telefone", $"Informe um telefone com até {CreateUsuarioRequest.TelefoneTamanhoMaximo} caracteres.");
        if (string.IsNullOrEmpty(request.Password))
            ModelState.AddModelError("password", "Informe a senha inicial.");
        if (request.Role is not (Roles.Admin or Roles.Editor or Roles.User))
            ModelState.AddModelError("role", "Selecione uma permissão válida.");
        if (request.DepartamentoIds is null)
            ModelState.AddModelError("departamentoIds", "Revise os departamentos selecionados.");

        if (!ModelState.IsValid)
            return CreateUserProblem(StatusCodes.Status400BadRequest);

        try
        {
            var result = await _sender.Send(request, HttpContext.RequestAborted);
            return Created(string.Empty, result);
        }
        catch (CreateUsuarioValidationException error)
        {
            foreach (var message in error.Messages)
                ModelState.AddModelError(error.Field, message);
            return CreateUserProblem(error.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest);
        }
        catch (Exception error) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError(error, "Falha inesperada no cadastro de usuário.");
            return Problem(statusCode: StatusCodes.Status500InternalServerError,
                title: "Não foi possível criar o usuário. Tente novamente.");
        }
    }

    private IActionResult CreateUserProblem(int status) => ValidationProblem(
        statusCode: status,
        title: "Revise os dados do novo usuário.",
        type: "urn:rapidwiki:create-user-validation",
        modelStateDictionary: ModelState);

    [Authorize(Permissions.Administracao.ConsultarPoliticaSenha)]
    [HttpGet("password_policy")]
    public IActionResult GetPasswordPolicy([FromServices] IOptions<IdentityOptions> identity)
        => Ok(identity.Value.Password);


    [Authorize(Permissions.Administracao.AtualizarUsuario)]
    [HttpPut("update_user")]
    public async Task<IActionResult> UpdateUsuario([FromBody] UpdateUsuarioRequest request)
    {
        if (request.Telefone?.Trim().Length > CreateUsuarioRequest.TelefoneTamanhoMaximo)
        {
            ModelState.AddModelError("telefone", $"Informe um telefone com até {CreateUsuarioRequest.TelefoneTamanhoMaximo} caracteres.");
            return ValidationProblem(ModelState);
        }

        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Administracao.AlterarStatusUsuario)]
    [HttpPut("update_user_status")]
    public async Task<IActionResult> UpdateUsuarioStatus([FromBody] UpdateUsuarioStatusRequest request)
    {
        await _sender.Send(request);
        return NoContent();
    }

    [Authorize(Permissions.Administracao.ListarUsuarios)]
    [HttpGet("get_users")]
    public async Task<IActionResult> GetUsers([FromQuery] int page = 1, [FromQuery] string? search = null)
    {
        var result = await _sender.Send(new GetUsuariosRequest(page, search));
        return Ok(result);
    }
}
