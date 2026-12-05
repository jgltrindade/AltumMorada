using AltumMorada.Application.Abstractions;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AltumMorada.Application.Auth;

/// <summary>
/// Login, renovação (rotação de refresh token com detecção de reuso), logout, sessões e troca de senha.
/// Regras: docs/architecture.md §3 e docs/business-rules.md §2.
/// </summary>
public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher hasher,
    ITokenService tokens,
    IAuditLogger audit,
    ICurrentUser currentUser,
    TimeProvider clock,
    IOptions<AuthOptions> options,
    IValidator<LoginRequest> loginValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator)
{
    private const string GenericFailure = "E-mail ou senha inválidos, ou acesso temporariamente bloqueado.";
    private readonly AuthOptions _opt = options.Value;

    // Hash fixo usado quando o e-mail não existe, para igualar o tempo de resposta.
    private static string? _dummyHash;

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        await loginValidator.ValidateAndThrowAsync(request, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var normalized = User.NormalizeEmail(request.Email);

        // Bloqueia a linha do usuário: logins simultâneos do mesmo usuário são serializados. Sem isso, o INSERT do
        // refresh token (lock compartilhado via FK) seguido do UPDATE do usuário (lock exclusivo) causa deadlock no InnoDB.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users
            .FromSql($"SELECT * FROM Users WHERE NormalizedEmail = {normalized} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (user is null)
        {
            _dummyHash ??= hasher.Hash("dummy-password-for-timing");
            hasher.Verify(_dummyHash, request.Password);
            audit.Log(AuditActions.LoginFailed, nameof(User), null, "Tentativa de login com e-mail não cadastrado");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw new AuthenticationFailedException(AuthErrors.InvalidCredentials, GenericFailure);
        }

        if (!user.IsActive || user.IsLockedOut(now))
        {
            audit.Log(AuditActions.LoginFailed, nameof(User), user.Id.ToString(),
                user.IsActive ? "Login recusado: usuário bloqueado temporariamente" : "Login recusado: usuário inativo");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw new AuthenticationFailedException(AuthErrors.InvalidCredentials, GenericFailure);
        }

        var check = hasher.Verify(user.PasswordHash, request.Password);
        if (check == PasswordCheck.Failed)
        {
            user.RegisterFailedLogin(now, _opt.MaxFailedLogins, TimeSpan.FromMinutes(_opt.LockoutMinutes));
            audit.Log(AuditActions.LoginFailed, nameof(User), user.Id.ToString(),
                user.IsLockedOut(now) ? "Senha incorreta; usuário bloqueado temporariamente" : "Senha incorreta");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw new AuthenticationFailedException(AuthErrors.InvalidCredentials, GenericFailure);
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
            user.UpgradePasswordHash(hasher.Hash(request.Password));

        user.RegisterSuccessfulLogin(now);
        var sessionId = Guid.NewGuid();
        var refresh = tokens.GenerateRefreshToken();
        var refreshEntity = new RefreshToken(user.Id, sessionId, refresh.Hash, now, ExpiryFor(now, now), now,
            currentUser.UserAgent, currentUser.IpAddress);
        db.RefreshTokens.Add(refreshEntity);
        audit.Log(AuditActions.Login, nameof(User), user.Id.ToString(), "Login realizado");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildSessionAsync(user, sessionId, refresh.Value, refreshEntity.ExpiresAt, ct);
    }

    public async Task<AuthSession> RefreshAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            throw new AuthenticationFailedException(AuthErrors.InvalidRefreshToken, "Sessão expirada. Entre novamente.");

        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var now = clock.GetUtcNow().UtcDateTime;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Bloqueia a linha do token: duas renovações simultâneas com o mesmo token são serializadas.
        var token = await db.RefreshTokens
            .FromSql($"SELECT * FROM RefreshTokens WHERE TokenHash = {hash} FOR UPDATE")
            .SingleOrDefaultAsync(ct);

        if (token is null || token.IsRevoked)
            throw new AuthenticationFailedException(AuthErrors.InvalidRefreshToken, "Sessão expirada. Entre novamente.");

        if (token.IsReplaced)
        {
            if (now - token.ReplacedAt!.Value <= TimeSpan.FromSeconds(_opt.RefreshReuseGraceSeconds))
            {
                // Outra aba renovou primeiro; o navegador já recebeu o cookie novo. Não é ataque.
                throw new AuthenticationFailedException(AuthErrors.RefreshConcurrent, "Sessão renovada em outra aba. Tente novamente.");
            }

            await RevokeFamilyAsync(token.FamilyId, now, "Reuso de refresh token detectado", ct);
            audit.Log(AuditActions.RefreshTokenReuse, nameof(User), token.UserId.ToString(),
                "Reuso de refresh token: todas as renovações desta sessão foram revogadas");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw new AuthenticationFailedException(AuthErrors.InvalidRefreshToken, "Sessão encerrada por segurança. Entre novamente.");
        }

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, ct);
        var sessionLimit = token.SessionStartedAt.AddDays(_opt.MaxSessionDays);
        if (token.IsExpired(now) || !user.IsActive || now >= sessionLimit)
        {
            await RevokeFamilyAsync(token.FamilyId, now, user.IsActive ? "Sessão expirada" : "Usuário inativo", ct);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw new AuthenticationFailedException(AuthErrors.InvalidRefreshToken, "Sessão expirada. Entre novamente.");
        }

        var refresh = tokens.GenerateRefreshToken();
        var replacement = new RefreshToken(user.Id, token.FamilyId, refresh.Hash, now,
            ExpiryFor(now, token.SessionStartedAt), token.SessionStartedAt, currentUser.UserAgent, currentUser.IpAddress);
        db.RefreshTokens.Add(replacement);
        token.MarkReplaced(now);
        await db.SaveChangesAsync(ct);
        token.LinkReplacement(replacement.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildSessionAsync(user, token.FamilyId, refresh.Value, replacement.ExpiresAt, ct);
    }

    /// <summary>Revoga a sessão do refresh token informado. Idempotente.</summary>
    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) return;
        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null) return;
        var now = clock.GetUtcNow().UtcDateTime;
        await RevokeFamilyAsync(token.FamilyId, now, "Logout", ct);
        audit.Log(AuditActions.Logout, nameof(User), token.UserId.ToString(), "Logout");
        await db.SaveChangesAsync(ct);
    }

    public async Task<SessionUser> GetCurrentUserAsync(long userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
                   ?? throw new AuthenticationFailedException(AuthErrors.InvalidCredentials, "Sessão inválida.");
        var (roles, permissions) = await UserPermissions.LoadAsync(db, userId, ct);
        return new SessionUser(user.Id, user.Name, user.Email, user.MustChangePassword, roles, permissions);
    }

    /// <summary>Troca a própria senha. Mantém a sessão atual e encerra as demais.</summary>
    public async Task<AuthSession> ChangePasswordAsync(long userId, Guid currentSessionId, ChangePasswordRequest request, CancellationToken ct)
    {
        await changePasswordValidator.ValidateAndThrowAsync(request, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.FromSql($"SELECT * FROM Users WHERE Id = {userId} FOR UPDATE").SingleAsync(ct);

        if (hasher.Verify(user.PasswordHash, request.CurrentPassword) == PasswordCheck.Failed)
            throw new ValidationException([new FluentValidation.Results.ValidationFailure(
                nameof(ChangePasswordRequest.CurrentPassword), "Senha atual incorreta.") { ErrorCode = AuthErrors.WrongCurrentPassword }]);

        user.SetPasswordHash(hasher.Hash(request.NewPassword), mustChange: false, now);

        var otherTokens = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId != currentSessionId && t.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var t in otherTokens) t.Revoke(now, "Senha alterada");

        // Nova família para a sessão atual: tokens anteriores (inclusive desta sessão) deixam de valer.
        var currentTokens = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == currentSessionId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in currentTokens) t.Revoke(now, "Senha alterada");

        var sessionId = Guid.NewGuid();
        var refresh = tokens.GenerateRefreshToken();
        var entity = new RefreshToken(user.Id, sessionId, refresh.Hash, now, ExpiryFor(now, now), now,
            currentUser.UserAgent, currentUser.IpAddress);
        db.RefreshTokens.Add(entity);
        audit.Log(AuditActions.PasswordChanged, nameof(User), user.Id.ToString(), "Senha alterada pelo próprio usuário");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildSessionAsync(user, sessionId, refresh.Value, entity.ExpiresAt, ct);
    }

    public async Task<IReadOnlyList<SessionInfo>> ListSessionsAsync(long userId, Guid? currentSessionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var active = await db.RefreshTokens.AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ReplacedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        return active
            .GroupBy(t => t.FamilyId)
            .Select(g => g.First())
            .Select(t => new SessionInfo(t.FamilyId, t.SessionStartedAt, t.CreatedAt, t.ExpiresAt, t.UserAgent, t.IpAddress,
                t.FamilyId == currentSessionId))
            .ToList();
    }

    /// <summary>Revoga uma sessão. O próprio usuário revoga as suas; quem tem users.manage revoga de qualquer usuário.</summary>
    public async Task RevokeSessionAsync(long ownerUserId, Guid sessionId, CancellationToken ct)
    {
        if (currentUser.UserId != ownerUserId && !currentUser.HasPermission(Domain.Security.Permissions.UsersManage))
            throw new ForbiddenException();

        var tokensInFamily = await db.RefreshTokens
            .Where(t => t.UserId == ownerUserId && t.FamilyId == sessionId && t.RevokedAt == null).ToListAsync(ct);
        if (tokensInFamily.Count == 0) throw new NotFoundException("Sessão", sessionId);

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var t in tokensInFamily) t.Revoke(now, "Sessão encerrada manualmente");
        audit.Log(AuditActions.SessionRevoked, nameof(User), ownerUserId.ToString(), "Sessão encerrada manualmente");
        await db.SaveChangesAsync(ct);
    }

    private DateTime ExpiryFor(DateTime now, DateTime sessionStartedAt)
    {
        var sliding = now.AddDays(_opt.RefreshTokenDays);
        var absolute = sessionStartedAt.AddDays(_opt.MaxSessionDays);
        return sliding < absolute ? sliding : absolute;
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTime now, string reason, CancellationToken ct)
    {
        var family = await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null).ToListAsync(ct);
        foreach (var t in family) t.Revoke(now, reason);
    }

    private async Task<AuthSession> BuildSessionAsync(User user, Guid sessionId, string refreshToken, DateTime refreshExpiresAt, CancellationToken ct)
    {
        var (roles, permissions) = await UserPermissions.LoadAsync(db, user.Id, ct);
        var access = tokens.CreateAccessToken(user, permissions, sessionId);
        var sessionUser = new SessionUser(user.Id, user.Name, user.Email, user.MustChangePassword, roles, permissions);
        return new AuthSession(sessionUser, access.Value, access.ExpiresAt, refreshToken, refreshExpiresAt, sessionId);
    }
}
