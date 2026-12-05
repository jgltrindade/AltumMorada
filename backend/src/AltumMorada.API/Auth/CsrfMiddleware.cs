using System.Security.Cryptography;
using System.Text;

namespace AltumMorada.API.Auth;

/// <summary>
/// Proteção CSRF por double-submit: requisições que alteram estado sob /api precisam do cabeçalho
/// X-CSRF-Token igual ao cookie am_csrf. Complementa SameSite=Strict.
/// </summary>
public sealed class CsrfMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (RequiresCheck(context.Request) && !IsValid(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await Results.Problem(statusCode: 403, title: "Token CSRF ausente ou inválido.",
                detail: "Recarregue a página e tente novamente.",
                extensions: new Dictionary<string, object?> { ["code"] = "csrf.invalid" }).ExecuteAsync(context);
            return;
        }
        await next(context);
    }

    private static bool RequiresCheck(HttpRequest request) =>
        request.Path.StartsWithSegments("/api") &&
        !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method));

    private static bool IsValid(HttpRequest request)
    {
        if (!request.Cookies.TryGetValue(AuthCookies.Csrf, out var cookie) || string.IsNullOrEmpty(cookie)) return false;
        var header = request.Headers[AuthCookies.CsrfHeader].ToString();
        if (string.IsNullOrEmpty(header)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(cookie), Encoding.UTF8.GetBytes(header));
    }
}
