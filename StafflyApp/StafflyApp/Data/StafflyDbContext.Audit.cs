using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using StafflyApp.Helpers;
using StafflyApp.Models;

namespace StafflyApp.Data;

public partial class StafflyDbContext
{
    private List<(EntityEntry Entry, EntityState State)> PendingAudit() => ChangeTracker.Entries()
        .Where(e => e.Entity is not AuditLog && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
        .Select(e => (e, e.State)).ToList();

    private void AddAudit(IEnumerable<(EntityEntry Entry, EntityState State)> changes)
    {
        foreach (var (entry, state) in changes)
        {
            var key = string.Join(", ", entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => $"{p.Metadata.Name}={p.CurrentValue}"));
            AuditLogs.Add(new AuditLog { UserID = UserSession.Instance.UserID > 0 ? UserSession.Instance.UserID : null,
                Action = $"DB_{state.ToString().ToUpperInvariant()}_{entry.Metadata.ClrType.Name}",
                Detail = $"{entry.Metadata.ClrType.Name}: {key}. Credential and personal-field values are omitted.", Timestamp = DateTime.Now });
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var changes = PendingAudit();
        if (changes.Count == 0) return base.SaveChanges(acceptAllChangesOnSuccess);
        using var ownedTransaction = Database.CurrentTransaction == null ? Database.BeginTransaction() : null;
        var result = base.SaveChanges(true);
        AddAudit(changes);
        base.SaveChanges(true);
        ownedTransaction?.Commit();
        return result;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var changes = PendingAudit();
        if (changes.Count == 0) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        await using var ownedTransaction = Database.CurrentTransaction == null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var result = await base.SaveChangesAsync(true, cancellationToken);
        AddAudit(changes);
        await base.SaveChangesAsync(true, cancellationToken);
        if (ownedTransaction != null) await ownedTransaction.CommitAsync(cancellationToken);
        return result;
    }
}
