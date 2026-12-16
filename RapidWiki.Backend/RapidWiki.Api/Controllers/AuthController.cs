using RapidWiki.Infrastructure.Services;
using RapidWiki.Application.Common.Authorization;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;
using RapidWiki.Api.Authentication;
using RapidWiki.Application.PasswordRecovery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RapidWiki.Application.ChangePassword;
using RapidWiki.Application.CreateRole;
using RapidWiki.Application.GetCurrentUser;
using RapidWiki.Application.SignIn;
using RapidWiki.Application.SignOut;

namespace RapidWiki.Api.Controllers;

[ApiController]
[Route("app/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly ISender _sender;

    public AuthController(ISender sender)
    {
        _sender = sender;
    }

    [Authorize(Permissions.Administracao.CriarRole)]
    [HttpPost("create_role")]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request)
    {
        var result = await _sender.Send(request);
        return Created(string.Empty, result);
    }

    [Authorize(Permissions.Administracao.ListarRoles)]
    [HttpGet("roles")]
    public async Task<IActionResult> ListRoles([FromServices] RoleService roles, CancellationToken ct) =>
        Ok(new { roles = await roles.ListAsync(ct), catalogo = Permissions.Padrao("gestor") });

    [Authorize(Permissions.Administracao.EditarRole)]
    [HttpPut("roles/{id:guid}/permissions")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] string[] permissions,
        [FromServices] RoleService roles, CancellationToken ct)
    {
        await roles.UpdateAsync(id, permissions, ct);
        return NoContent();
    }

    [HttpPost("sign_in")]
    public async Task<IActionResult> SignIn([FromBody] SignInRequest request)
    {
        var result = await _sender.Send(request);
        return Ok(result);
    }

    [Authorize(Permissions.Sessao.Consultar)]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var result = await _sender.Send(new GetCurrentUserRequest());
        return Ok(new
        {
            result.Id, result.Nome, result.Role, result.DeveAlterarSenha,
            nivel = User.FindFirst(Permissions.LevelClaim)?.Value,
            permissoes = User.FindAll(Permissions.Claim).Select(claim => claim.Value).Distinct()
        });
    }

    [Authorize(Permissions.Sessao.AlterarSenha)]
    [HttpPut("change_password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        await _sender.Send(request);
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting(PasswordRecoveryConfiguration.RequestPolicy)]
    [RequestSizeLimit(8192)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        if (!await _sender.Send(request, ct))
            return Problem(statusCode: 400, title: "Informe um e-mail válido.");

        return Accepted(new { message = "Se o e-mail informado estiver cadastrado, você receberá as instruções para redefinir sua senha." });
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting(PasswordRecoveryConfiguration.ResetPolicy)]
    [RequestSizeLimit(8192)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var status = await _sender.Send(request, ct);
        if (status == PasswordResetStatus.Success)
        {
            await _sender.Send(new SignOutRequest(), CancellationToken.None);
            return NoContent();
        }

        var policy = status == PasswordResetStatus.PasswordPolicy;
        return Problem(statusCode: 400,
            title: policy ? "A senha não atende aos requisitos de segurança." : "O link de redefinição é inválido ou expirou.",
            extensions: new Dictionary<string, object?> { ["code"] = policy ? "password_policy" : "invalid_reset_link" });
    }

    [Authorize(Permissions.Sessao.Sair)]
    [HttpPost("sign_out")]
    public async Task<IActionResult> SignOutUser()
    {
        await _sender.Send(new SignOutRequest());
        return NoContent();
    }
}
