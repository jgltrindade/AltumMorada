using AltumMorada.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace AltumMorada.Application.Auth;

public static class UserPermissions
{
    public static async Task<(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> LoadAsync(
        IAppDbContext db, long userId, CancellationToken ct)
    {
        var roles = await db.UserRoles.Where(ur => ur.UserId == userId)
            .Select(ur => ur.Role!.Name).OrderBy(n => n).ToListAsync(ct);
        var permissions = await db.RolePermissions
            .Where(rp => db.UserRoles.Any(ur => ur.UserId == userId && ur.RoleId == rp.RoleId))
            .Select(rp => rp.Permission!.Code).Distinct().OrderBy(c => c).ToListAsync(ct);
        return (roles, permissions);
    }
}
