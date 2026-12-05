using AltumMorada.Domain.Security;

namespace AltumMorada.UnitTests.Security;

public class RefreshTokenTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private static RefreshToken NewToken() => new(1, Guid.NewGuid(), new string('a', 64), Now, Now.AddDays(7), Now, "ua", "127.0.0.1");

    [Fact]
    public void New_token_is_usable_until_expiration()
    {
        var token = NewToken();
        Assert.True(token.IsUsable(Now));
        Assert.True(token.IsUsable(Now.AddDays(7).AddTicks(-1)));
        Assert.False(token.IsUsable(Now.AddDays(7)));
    }

    [Fact]
    public void Replaced_or_revoked_token_is_not_usable()
    {
        var replaced = NewToken();
        replaced.MarkReplaced(Now);
        Assert.False(replaced.IsUsable(Now));

        var revoked = NewToken();
        revoked.Revoke(Now, "Logout");
        Assert.False(revoked.IsUsable(Now));
        Assert.Equal("Logout", revoked.RevokedReason);
    }

    [Fact]
    public void Revoke_is_idempotent_and_keeps_first_reason()
    {
        var token = NewToken();
        token.Revoke(Now, "Primeiro");
        token.Revoke(Now.AddMinutes(1), "Segundo");
        Assert.Equal("Primeiro", token.RevokedReason);
        Assert.Equal(Now, token.RevokedAt);
    }

    [Fact]
    public void Long_user_agent_is_truncated()
    {
        var token = new RefreshToken(1, Guid.NewGuid(), "h", Now, Now.AddDays(1), Now, new string('x', 500), null);
        Assert.Equal(300, token.UserAgent!.Length);
    }
}
