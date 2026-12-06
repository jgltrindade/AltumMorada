using System.Text.Json;
using AltumMorada.Application.Auth;
using AltumMorada.Application.Common;
using AltumMorada.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace AltumMorada.API.Infrastructure;

/// <summary>Converte exceções em ProblemDetails com código estável (extensão "code").</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem = exception switch
        {
            ValidationException v => Validation(v),
            AuthenticationFailedException a => Problem(401, a.Message, a.Code),
            ForbiddenException f => Problem(403, f.Message, "forbidden"),
            NotFoundException n => Problem(404, n.Message, "not_found"),
            ConflictException c => Problem(409, c.Message, c.Code),
            DbUpdateConcurrencyException => Problem(409, "O registro foi alterado por outra pessoa. Recarregue e tente novamente.", "concurrency"),
            DbUpdateException { InnerException: MySqlException { Number: 1062 } } =>
                Problem(409, "Já existe um registro com estes dados.", "duplicate"),
            BusinessRuleException b => Problem(422, b.Message, b.Code),
            // Deadlock (1213) ou espera de bloqueio esgotada (1205): o MySQL desfez a operação; repetir é seguro.
            _ when MySqlError(exception) is 1213 or 1205 =>
                Problem(409, "O sistema estava ocupado com outra operação sobre os mesmos dados. Tente novamente.", "transient"),
            _ => Problem(500, "Erro inesperado. Tente novamente ou contate o administrador.", "unexpected"),
        };

        if (problem.Status >= 500)
            logger.LogError(exception, "Erro não tratado em {Method} {Path}", context.Request.Method, context.Request.Path);
        else if (problem.Extensions["code"] is "transient")
            logger.LogWarning(exception, "Conflito transitório de bloqueio em {Method} {Path}", context.Request.Method, context.Request.Path);
        else if (problem.Status == 409)
            logger.LogInformation("Conflito em {Path}: {Code}", context.Request.Path, problem.Extensions["code"]);

        problem.Extensions["traceId"] = context.TraceIdentifier;
        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }

    private static int? MySqlError(Exception? exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is MySqlException mysql) return mysql.Number;
        return null;
    }

    private static ProblemDetails Problem(int status, string title, string code)
    {
        var p = new ProblemDetails { Status = status, Title = title };
        p.Extensions["code"] = code;
        return p;
    }

    private static ValidationProblemDetails Validation(ValidationException ex)
    {
        var errors = ex.Errors
            .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
        var p = new ValidationProblemDetails(errors) { Status = 400, Title = "Verifique os dados informados." };
        p.Extensions["code"] = "validation";
        return p;
    }
}
