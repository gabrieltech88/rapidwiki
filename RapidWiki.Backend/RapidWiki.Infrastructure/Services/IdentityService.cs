using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using RapidWiki.Application.Exceptions;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Application.Common.Dto;
using RapidWiki.Application.CreateUsuario;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Services;

public class IdentityService : IIdentityService
{
    private readonly UserManager<IdentityUser<Guid>> _userManager;

    private readonly RapidWikiDbContext _db;

    public IdentityService(UserManager<IdentityUser<Guid>> userManager, RapidWikiDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<Guid> CreateUsuarioAsync(Guid id, string email, string password, string role, string? telefone)
    {
        role = await ResolveRole(role, creating: true);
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
        await LockAdminAsync();
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            throw new KeyNotFoundException("Usuário não encontrado no Identity.");
        }

        role = await ResolveRole(role, creating: false);
        var currentRoles = await _userManager.GetRolesAsync(identityUser);
        if (role != "Admin")
            await ProtectLastAdminAsync(identityUser.Id, currentRoles);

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

        if (currentRoles.Count == 1 && currentRoles.Contains(role))
        {
            return;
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

        if (!currentRoles.Contains(role))
            Ensure(await _userManager.AddToRoleAsync(identityUser, role));
        Ensure(await _userManager.UpdateSecurityStampAsync(identityUser));
    }

    private async Task<string> ResolveRole(string name, bool creating)
    {
        var normalized = _userManager.NormalizeName(name?.Trim());
        var role = await _db.Roles.SingleOrDefaultAsync(candidate => candidate.NormalizedName == normalized);
        if (role?.Name is not { } canonical)
        {
            if (creating)
                throw new CreateUsuarioValidationException("role", ["Selecione uma role cadastrada."]);
            throw new ConflictException("Selecione uma role cadastrada.");
        }
        return canonical;
    }

    private async Task LockAdminAsync() =>
        await _db.Roles.FromSqlRaw("SELECT * FROM AspNetRoles WHERE NormalizedName = 'ADMIN' FOR UPDATE")
            .AsNoTracking().ToListAsync();

    private async Task ProtectLastAdminAsync(Guid userId, IList<string> roles)
    {
        if (!roles.Contains("Admin"))
            return;

        var otherActive = await (from user in _db.Users
                                 join membership in _db.UserRoles on user.Id equals membership.UserId
                                 join role in _db.Roles on membership.RoleId equals role.Id
                                 where user.Id != userId && user.EmailConfirmed && role.NormalizedName == "ADMIN"
                                 select user.Id).AnyAsync();
        if (!otherActive)
            throw new ConflictException("Mantenha pelo menos um administrador ativo.");
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new ConflictException("A conta foi alterada. Atualize a página e tente novamente.");
    }

    public async Task UpdateUsuarioStatusAsync(Guid id, bool ativo)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        await LockAdminAsync();
        var identityUser = await _userManager.FindByIdAsync(id.ToString());

        if (identityUser is null)
        {
            throw new KeyNotFoundException("Usuário não encontrado no Identity.");
        }

        if (!ativo)
            await ProtectLastAdminAsync(id, await _userManager.GetRolesAsync(identityUser));

        if (identityUser.EmailConfirmed != ativo)
        {
            identityUser.EmailConfirmed = ativo;
            Ensure(await _userManager.UpdateSecurityStampAsync(identityUser));
        }
        await transaction.CommitAsync();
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
