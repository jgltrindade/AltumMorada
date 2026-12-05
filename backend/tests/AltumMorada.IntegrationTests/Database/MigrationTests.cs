using AltumMorada.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.IntegrationTests.Database;

public class MigrationTests(ApiFactory factory)
{
    [Fact]
    public async Task All_migrations_are_applied_and_model_matches_migrations()
    {
        var (pending, hasModelChanges) = await factory.WithDbAsync(async db =>
            ((await db.Database.GetPendingMigrationsAsync()).ToList(), db.Database.HasPendingModelChanges()));
        Assert.Empty(pending);
        Assert.False(hasModelChanges, "Há alterações no modelo sem migration correspondente.");
    }

    [Fact]
    public async Task Seed_is_idempotent_and_creates_catalog_and_roles()
    {
        var counts = await factory.WithDbAsync(async db => (await db.Permissions.CountAsync(), await db.Roles.CountAsync()));
        Assert.Equal(Domain.Security.Permissions.All.Count, counts.Item1);
        Assert.Equal(4, counts.Item2);
    }

    [Fact]
    public async Task Database_rejects_duplicate_normalized_email()
    {
        var email = ApiFactory.UniqueEmail("dup");
        await factory.CreateUserAsync(email, Domain.Security.SystemRoles.Assistant);
        await Assert.ThrowsAsync<DbUpdateException>(() => factory.CreateUserAsync(email.ToUpperInvariant(), Domain.Security.SystemRoles.Assistant));
    }
}
