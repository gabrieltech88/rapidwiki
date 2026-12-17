using Microsoft.EntityFrameworkCore;
using RapidWiki.Application.Communication;

namespace RapidWiki.Infrastructure.Communication;

internal sealed class OutboxEvent
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool Expanded { get; set; }
    public bool ExplicitAudience { get; set; }
    public bool Cancelled { get; set; }
    public DateTime? AvailableAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public ICollection<CommunicationTarget> Targets { get; set; } = [];
    public string ResourceKind { get; set; } = "";
    public Guid ResourceId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? RoleId { get; set; }
    public string? RoleLevel { get; set; }
    public string Subject { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Internal { get; set; }
    public bool Email { get; set; }
}

internal sealed class CommunicationTarget
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }
}

internal enum DeliveryStatus
{
    Pending,
    Delivered,
    Suppressed,
    Failed
}

internal sealed class CommunicationDelivery
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }
    public CommunicationChannel Channel { get; set; }
    public DeliveryStatus Status { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int Attempts { get; set; }
    public DateTime? ReadAt { get; set; }
}

internal static class CommunicationPersistence
{
    public static void MapCommunication(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxEvent>(entity =>
        {
            entity.ToTable("CommunicationOutbox");
            entity.Property(item => item.ResourceKind).HasMaxLength(100);
            entity.Property(item => item.RoleLevel).HasMaxLength(10);
            entity.Property(item => item.Subject).HasMaxLength(250);
            entity.HasIndex(item => new { item.Expanded, item.Cancelled, item.AvailableAt });
            entity.HasIndex(item => new { item.ResourceKind, item.ResourceId });
            entity.HasMany(item => item.Targets).WithOne().HasForeignKey(target => target.EventId);
        });
        modelBuilder.Entity<CommunicationTarget>(entity =>
        {
            entity.ToTable("CommunicationTargets");
            entity.HasKey(item => new { item.EventId, item.UserId });
        });
        modelBuilder.Entity<CommunicationDelivery>(entity =>
        {
            entity.ToTable("CommunicationDeliveries");
            entity.HasKey(item => new { item.EventId, item.UserId, item.Channel });
            entity.HasIndex(item => new { item.Status, item.NextAttemptAt });
            entity.HasIndex(item => new { item.UserId, item.Channel, item.Status, item.ReadAt });
            entity.HasOne<OutboxEvent>().WithMany().HasForeignKey(item => item.EventId);
        });
    }
}
