using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Services;

public class IdentityService : IIdentityService
{
    private readonly UserManager<IdentityUser<Guid>> _userManager;

    public IdentityService(UserManager<IdentityUser<Guid>> userManager)
    {
        _userManager = userManager;
    }

    public async Task<Guid> CreateUsuarioAsync(Guid id, string email, string password, string role, string? telefone)
    {
        var identityUser = new IdentityUser<Guid>
        {
            Id = id,
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            PhoneNumber = NormalizarTelefone(telefone)
        };

        IdentityResult result;
        try
        {
            result = await _userManager.CreateAsync(identityUser, password);
        }
        catch (DbUpdateException error) when (
            error.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry } duplicate &&
            error.Entries.Any(entry => ReferenceEquals(entry.Entity, identityUser)) &&
            duplicate.Message.Contains("UserNameIndex", StringComparison.Ordinal))
        {
            throw DuplicateEmail();
        }

        if (!result.Succeeded)
        {
            var codes = result.Errors.Select(error => error.Code).ToArray();
            if (codes.Any(code => code is "DuplicateEmail" or "DuplicateUserName"))
                throw DuplicateEmail();
            if (codes.Any(code => code is "InvalidEmail" or "InvalidUserName"))
                throw new CreateUsuarioValidationException("email", ["Informe um e-mail com caracteres aceitos pelo cadastro."]);

            var policy = _userManager.Options.Password;
            var messages = codes.Select(code => code switch
            {
                "PasswordTooShort" => $"Use pelo menos {policy.RequiredLength} caracteres.",
                "PasswordRequiresUpper" => "Inclua uma letra maiúscula de A a Z.",
                "PasswordRequiresLower" => "Inclua uma letra minúscula de a a z.",
                "PasswordRequiresDigit" => "Inclua um número de 0 a 9.",
                "PasswordRequiresNonAlphanumeric" => "Inclua um caractere especial, como ! ou @.",
                "PasswordRequiresUniqueChars" => $"Use pelo menos {policy.RequiredUniqueChars} caracteres diferentes.",
                _ => null
            }).OfType<string>().ToArray();

            if (messages.Length == codes.Length && messages.Length > 0)
                throw new CreateUsuarioValidationException("password", messages);

            throw new InvalidOperationException("O Identity não conseguiu criar a conta.");
        }

        var roleResult = await _userManager.AddToRoleAsync(identityUser, role);

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException("O Identity não conseguiu atribuir a permissão inicial.");
        }

        return identityUser.Id;
    }

    private static CreateUsuarioValidationException DuplicateEmail() =>
        new("email", ["Já existe um usuário com este e-mail."], conflict: true);

    // Telefone é texto livre e opcional: vazio vira nulo.
    private static string? NormalizarTelefone(string? telefone) =>
        string.IsNullOrWhiteSpace(telefone) ? null : telefone.Trim();

    public async Task UpdateUsuarioAsync(Guid id, string email, string role, string? telefone)
    {
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            throw new KeyNotFoundException("Usuário não encontrado no Identity.");
        }

        identityUser.Email = email;
        identityUser.UserName = email;
        identityUser.PhoneNumber = NormalizarTelefone(telefone);

        var updateResult = await _userManager.UpdateAsync(identityUser);

        if (!updateResult.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(", ", updateResult.Errors.Select(x => x.Description))
            );
        }

        var currentRoles = await _userManager.GetRolesAsync(identityUser);

        if (currentRoles.Count == 1 && currentRoles.Contains(role))
        {
            return;
        }

        if (!currentRoles.Contains(role))
        {
            var addRoleResult = await _userManager.AddToRoleAsync(identityUser, role);

            if (!addRoleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    string.Join(", ", addRoleResult.Errors.Select(x => x.Description))
                );
            }
        }

        var rolesToRemove = currentRoles
            .Where(currentRole => currentRole != role)
            .ToList();

        if (rolesToRemove.Count > 0)
        {
            var removeRoleResult = await _userManager.RemoveFromRolesAsync(identityUser, rolesToRemove);

            if (!removeRoleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    string.Join(", ", removeRoleResult.Errors.Select(x => x.Description))
                );
            }
        }
    }

    public async Task UpdateUsuarioStatusAsync(Guid id, bool ativo)
    {
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            throw new KeyNotFoundException("Usuário não encontrado no Identity.");
        }

        identityUser.EmailConfirmed = ativo;

        var result = await _userManager.UpdateAsync(identityUser);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join(", ", result.Errors.Select(x => x.Description))
            );
        }
    }

    public async Task ChangePasswordAsync(Guid id, string senhaAtual, string novaSenha)
    {
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            throw new KeyNotFoundException("Usuário não encontrado no Identity.");
        }

        var result = await _userManager.ChangePasswordAsync(
            identityUser,
            senhaAtual,
            novaSenha
        );

        if (!result.Succeeded)
        {
            var passwordMismatch = result.Errors.Any(error =>
                error.Code == "PasswordMismatch"
            );

            if (passwordMismatch)
            {
                throw new UnauthorizedAccessException("Senha atual incorreta.");
            }

            throw new InvalidOperationException(
                string.Join(", ", result.Errors.Select(x => x.Description))
            );
        }
    }

    public async Task<UsuarioIdentityDto?> GetUsuarioAsync(Guid id)
    {
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(identityUser);

        return new UsuarioIdentityDto
        {
            Id = identityUser.Id,
            Email = identityUser.Email ?? string.Empty,
            Telefone = identityUser.PhoneNumber,
            Role = roles.FirstOrDefault() ?? string.Empty,
            Ativo = identityUser.EmailConfirmed
        };
    }
}
