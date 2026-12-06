using AltumMorada.Application.Abstractions;
using AltumMorada.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AltumMorada.Infrastructure.Persistence.Interceptors;

/// <summary>Preenche CreatedAt/By, UpdatedAt/By e incrementa Version antes de salvar.</summary>
internal sealed class AuditableEntityInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;
        var now = clock.GetUtcNow().UtcDateTime;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is IAuditable auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    auditable.CreatedAt = now;
                    auditable.CreatedById ??= userId;
                }
                else if (entry.State == EntityState.Modified && (entry.Entity is not IVersioned || HasVersionedChanges(entry)))
                {
                    auditable.UpdatedAt = now;
                    auditable.UpdatedById = userId;
                }
            }

            if (entry.Entity is IVersioned versioned)
            {
                if (entry.State == EntityState.Added) versioned.Version = 1;
                else if ((entry.State == EntityState.Modified && HasVersionedChanges(entry)) || HasOwnedOrCollectionChanges(entry))
                    versioned.Version++;
            }
        }
    }

    // Propriedades complexas (ex.: Address) não aparecem em entry.Properties.
    private static bool HasVersionedChanges(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry) =>
        entry.ComplexProperties.Any(c => c.IsModified) ||
        entry.Properties.Any(p => p.IsModified &&
            p.Metadata.PropertyInfo?.IsDefined(typeof(NotVersionedAttribute), inherit: true) != true &&
            p.Metadata.Name is not (nameof(IAuditable.UpdatedAt) or nameof(IAuditable.UpdatedById) or nameof(IVersioned.Version)));

    // Alterar somente coleções (ex.: perfis do usuário) também deve invalidar a versão.
    private static bool HasOwnedOrCollectionChanges(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        if (entry.State != EntityState.Unchanged) return false;
        foreach (var nav in entry.Collections)
        {
            if (nav.CurrentValue is null) continue;
            foreach (var item in nav.CurrentValue)
            {
                var state = entry.Context.Entry(item).State;
                if (state is EntityState.Added or EntityState.Deleted or EntityState.Modified)
                {
                    entry.State = EntityState.Modified;
                    return true;
                }
            }
        }
        return false;
    }
}
