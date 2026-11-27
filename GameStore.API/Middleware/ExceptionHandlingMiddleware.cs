using System.Text.Json;
using GameStore.Application.Common.Exceptions;
using GameStore.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace GameStore.API.Middleware;

/// <summary>
/// Один обработчик ошибок на весь API: клиент всегда получает ProblemDetails,
/// а не HTML-страницу со стектрейсом.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Клиент закрыл соединение — это не ошибка сервера.
            _logger.LogDebug("Запрос {Path} отменён клиентом", context.Request.Path);
        }
        catch (Exception exception)
        {
            await WriteProblemAsync(context, exception);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            // Ответ уже ушёл клиенту — переписать его нельзя, только зафиксировать в логах.
            _logger.LogError(exception, "Ответ уже начал отправляться, ошибку не показать");
            return;
        }

        var (statusCode, title, code, errors) = Map(exception);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Необработанная ошибка: {Path}", context.Request.Path);
        }
        else
        {
            _logger.LogWarning(
                "Запрос {Method} {Path} отклонён ({Status}): {Message}",
                context.Request.Method, context.Request.Path, statusCode, exception.Message);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode >= StatusCodes.Status500InternalServerError
                ? "Внутренняя ошибка сервера. Повторите попытку позже."
                : exception.Message,
            Instance = context.Request.Path
        };

        problem.Extensions["code"] = code;

        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, SerializerOptions));
    }

    private static (int StatusCode, string Title, string Code, IReadOnlyDictionary<string, string[]>? Errors) Map(
        Exception exception) => exception switch
    {
        ValidationException validation => (
            StatusCodes.Status400BadRequest,
            "Ошибка валидации",
            "validation_error",
            validation.Errors),

        DomainException => (
            StatusCodes.Status400BadRequest,
            "Нарушено бизнес-правило",
            "domain_error",
            null),

        NotFoundException => (
            StatusCodes.Status404NotFound,
            "Не найдено",
            "not_found",
            null),

        ConflictException => (
            StatusCodes.Status409Conflict,
            "Конфликт состояния",
            "conflict",
            null),

        UnauthorizedException => (
            StatusCodes.Status401Unauthorized,
            "Требуется авторизация",
            "unauthorized",
            null),

        ForbiddenException => (
            StatusCodes.Status403Forbidden,
            "Доступ запрещён",
            "forbidden",
            null),

        PaymentException => (
            StatusCodes.Status502BadGateway,
            "Ошибка платёжной системы",
            "payment_provider_error",
            null),

        _ => (
            StatusCodes.Status500InternalServerError,
            "Внутренняя ошибка",
            "internal_error",
            null)
    };
}
