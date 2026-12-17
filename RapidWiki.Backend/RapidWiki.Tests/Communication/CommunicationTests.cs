using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services.PasswordRecovery;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Communication;

public sealed class CommunicationTests(GmudMySqlFixture fixture) : IClassFixture<GmudMySqlFixture>
{
    private static readonly CommunicationContent Content = new("Assunto", "Texto");

    [MySqlGmudFact]
    public async Task OnlyCommittedEventsAreExpanded()
    {
        await using var producer = fixture.AbrirContexto();
        await using var consumer = fixture.AbrirContexto();
        var user = new User(Guid.NewGuid());
        var store = Store(producer, user, new Access());
        var processor = Processor(consumer, user, new Access(), new Email());

        await using var transaction = await producer.Database.BeginTransactionAsync();
        producer.Usuarios.Add(new Usuario(user.Id, "Rollback"));
        var eventId = store.Enqueue(new("test", Guid.NewGuid()), new(UserId: user.Id), Content,
            CommunicationChannel.Internal);
        await producer.SaveChangesAsync();
        Assert.False(await processor.ExpandAsync(default));
        await transaction.RollbackAsync();
        Assert.False(await processor.ExpandAsync(default));
        Assert.False(await consumer.Set<OutboxEvent>().AnyAsync(item => item.Id == eventId));
        Assert.False(await consumer.Usuarios.AnyAsync(item => item.Id == user.Id));
    }

    [MySqlGmudFact]
    public async Task RetryUsesCurrentAddressAndPersistsOneDeliveryPerChannel()
    {
        await using var producer = fixture.AbrirContexto();
        var user = new User(Guid.NewGuid());
        var ignored = new User(Guid.NewGuid());
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = "Custom", NormalizedName = "CUSTOM" };
        var otherRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = "Other", NormalizedName = "OTHER" };
        var department = new Departamento("Equipe de comunicação");
        producer.AddRange(role, otherRole, department,
            new IdentityRoleClaim<Guid> { RoleId = role.Id, ClaimType = CommunicationStore.RoleLevelClaim, ClaimValue = "gestor" },
            new IdentityRoleClaim<Guid> { RoleId = otherRole.Id, ClaimType = CommunicationStore.RoleLevelClaim, ClaimValue = "leitor" },
            new IdentityUserRole<Guid> { RoleId = role.Id, UserId = user.Id },
            new IdentityUserRole<Guid> { RoleId = otherRole.Id, UserId = ignored.Id });
        var account = AddUser(producer, user, "old@example.test", department);
        AddUser(producer, ignored, "ignored@example.test", department);

        var access = new Access();
        var store = Store(producer, user, access);
        var eventId = store.Enqueue(new("test", Guid.NewGuid()),
            new(DepartmentId: department.Id, RoleLevel: "gestor"), Content,
            CommunicationChannel.Internal, CommunicationChannel.Email, CommunicationChannel.Email);
        await producer.SaveChangesAsync();

        var email = new Email { Fail = true };
        await using (var worker = fixture.AbrirContexto())
        {
            var processor = Processor(worker, user, access, email);
            Assert.True(await processor.ExpandAsync(default));
            Assert.False(await processor.ExpandAsync(default));
            Assert.True(await processor.DeliverAsync(default));
            Assert.True(await processor.DeliverAsync(default));
            Assert.False(await processor.DeliverAsync(default));
        }
        Assert.Equal(Content, await store.ReadAsync(eventId, default));
        var pending = await producer.Set<CommunicationDelivery>().SingleAsync(item =>
            item.EventId == eventId && item.Channel == CommunicationChannel.Email);
        Assert.Equal(1, pending.Attempts);
        Assert.Equal(DeliveryStatus.Pending, pending.Status);
        pending.NextAttemptAt = DateTime.UtcNow.AddMinutes(-1);
        account.Email = "new@example.test";
        await producer.SaveChangesAsync();

        email.Fail = false;
        email.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        email.Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var first = fixture.AbrirContexto();
        await using var second = fixture.AbrirContexto();
        var sending = Processor(first, user, access, email).DeliverAsync(default);
        try
        {
            await email.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var contenderDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Assert.False(await Processor(second, user, access, email).DeliverAsync(contenderDeadline.Token));
        }
        finally
        {
            email.Release.TrySetResult();
            Assert.True(await sending);
        }
        Assert.Equal(new[] { "old@example.test", "new@example.test" }, email.Attempts);
        Assert.False(await Processor(second, user, access, email).DeliverAsync(default));
        var persisted = await second.Set<CommunicationDelivery>().Where(item => item.EventId == eventId)
            .AsNoTracking().ToListAsync();
        Assert.Equal(2, persisted.Count);
        Assert.All(persisted, item => Assert.Equal(DeliveryStatus.Delivered, item.Status));
        access.Allowed = false;
        Assert.Null(await store.ReadAsync(eventId, default));
    }

    [MySqlGmudFact]
    public async Task RevocationAfterExpansionSuppressesEmailAndLegacyRolesRequireMissingClaim()
    {
        await using var producer = fixture.AbrirContexto();
        var legacy = new User(Guid.NewGuid());
        var overridden = new User(Guid.NewGuid());
        var role = new IdentityRole<Guid> { Id = Guid.NewGuid(), NormalizedName = "EDITOR" };
        var anotherRole = new IdentityRole<Guid> { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
        producer.AddRange(role, anotherRole,
            new IdentityUserRole<Guid> { RoleId = role.Id, UserId = legacy.Id },
            new IdentityUserRole<Guid> { RoleId = anotherRole.Id, UserId = overridden.Id },
            new IdentityRoleClaim<Guid> { RoleId = anotherRole.Id, ClaimType = CommunicationStore.RoleLevelClaim, ClaimValue = "editor" });
        AddUser(producer, legacy, "legacy@example.test", null);
        AddUser(producer, overridden, "override@example.test", null);
        var access = new Access();
        var store = Store(producer, legacy, access);
        var eventId = store.Enqueue(new("test", Guid.NewGuid()), new(RoleLevel: "editor"), Content,
            CommunicationChannel.Email);
        var emptyEvent = store.Enqueue(new("test", Guid.NewGuid()), new(RoleLevel: "admin"), Content,
            CommunicationChannel.Email);
        await producer.SaveChangesAsync();

        var email = new Email();
        await using var worker = fixture.AbrirContexto();
        var processor = Processor(worker, legacy, access, email);
        Assert.True(await processor.ExpandAsync(default));
        Assert.True(await processor.ExpandAsync(default));
        access.Allowed = false;
        Assert.True(await processor.DeliverAsync(default));
        Assert.True(await processor.DeliverAsync(default));
        Assert.Empty(email.Attempts);
        Assert.Empty(await worker.Set<CommunicationDelivery>().Where(item => item.EventId == emptyEvent).ToListAsync());
        var rows = await worker.Set<CommunicationDelivery>().Where(item => item.EventId == eventId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, item => Assert.Equal(DeliveryStatus.Suppressed, item.Status));
    }

    private static IdentityUser<Guid> AddUser(RapidWikiDbContext db, User user, string address, Departamento? department)
    {
        var account = new IdentityUser<Guid> { Id = user.Id, Email = address, EmailConfirmed = true };
        var profile = new Usuario(user.Id, address);
        if (department is not null)
            profile.Departamentos.Add(department);

        db.AddRange(account, profile);
        return account;
    }

    private static CommunicationStore Store(RapidWikiDbContext db, User user, Access access) =>
        new(db, user, [access]);

    private static CommunicationProcessor Processor(RapidWikiDbContext db, User user, Access access, Email email) =>
        new(db, Store(db, user, access), email, NullLogger<CommunicationProcessor>.Instance,
            Options.Create(new PasswordRecoveryOptions()));

    private sealed record User(Guid Id) : ICurrentUser
    {
        public bool IsInRole(string role) => throw new NotSupportedException();
        public string Role => throw new NotSupportedException();
    }

    private sealed class Access : ICommunicationResourceAccess
    {
        public string ResourceKind => "test";
        public bool Allowed { get; set; } = true;
        public Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken cancellationToken) =>
            Task.FromResult(Allowed);
    }

    private sealed class Email : IEmailService
    {
        public bool Fail { get; set; }
        public List<string> Attempts { get; } = [];
        public TaskCompletionSource? Started { get; set; }
        public TaskCompletionSource? Release { get; set; }

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Attempts.Add(message.Recipient);
            if (Fail)
                throw new IOException();

            Started?.TrySetResult();
            if (Release is not null)
                await Release.Task.WaitAsync(cancellationToken);
        }
    }
}
