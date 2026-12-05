using System.Text.Json.Nodes;
using AltumMorada.Infrastructure.Auditing;

namespace AltumMorada.UnitTests.Auditing;

public class AuditSanitizerTests
{
    [Fact]
    public void Sensitive_fields_are_masked_recursively()
    {
        var node = JsonNode.Parse("""
            { "name": "Ana", "password": "x", "before": { "PasswordHash": "h", "email": "a@b.c" },
              "items": [ { "refreshToken": "t", "bankAccount": "123" } ], "pixKey": "k" }
            """);
        AuditLogger.Sanitize(node);
        var json = node!.ToJsonString();
        Assert.Contains("\"name\":\"Ana\"", json);
        Assert.Contains("\"email\":\"a@b.c\"", json);
        Assert.DoesNotContain("\"x\"", json);
        Assert.DoesNotContain("\"h\"", json);
        Assert.DoesNotContain("\"t\"", json);
        Assert.DoesNotContain("123", json);
        Assert.DoesNotContain("\"k\"", json);
    }
}
