using System.Text.Json;
using Sarthi.Models;

namespace Sarthi.Middleware;

public sealed class ApiResponseMiddleware
{
    private readonly RequestDelegate _next;

    public ApiResponseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var originalBody = context.Response.Body;

        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        try
        {
            await _next(context);
            await WriteEnvelopeAsync(context, originalBody, responseBody);
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }

    private static async Task WriteEnvelopeAsync(
        HttpContext context,
        Stream originalBody,
        MemoryStream responseBody)
    {
        if (context.Request.Method.Equals(HttpMethods.Head, StringComparison.OrdinalIgnoreCase) ||
            IsNonApiResponse(context.Request.Path))
        {
            responseBody.Position = 0;
            await responseBody.CopyToAsync(originalBody);
            return;
        }

        responseBody.Position = 0;
        var body = await new StreamReader(responseBody).ReadToEndAsync();
        var isSuccess = context.Response.StatusCode is >= 200 and < 300;

        var envelope = new ApiResponse
        {
            StatusCode = isSuccess ? 1 : 0,
            Data = isSuccess ? ParseBody(body, context.Response.ContentType) : null,
            ErrorMessage = isSuccess ? null : GetErrorMessage(body, context.Response.ContentType, context.Response.StatusCode)
        };

        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength = null;

        await JsonSerializer.SerializeAsync(originalBody, envelope);
    }

    private static object? ParseBody(string body, string? contentType)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        if (contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true)
        {
            try
            {
                return JsonSerializer.Deserialize<JsonElement>(body);
            }
            catch (JsonException)
            {
            }
        }

        return body;
    }

    private static string GetErrorMessage(string body, string? contentType, int statusCode)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return $"Request failed with status code {statusCode}.";
        }

        if (contentType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                if (root.ValueKind == JsonValueKind.String)
                {
                    return root.GetString() ?? string.Empty;
                }

                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                    {
                        return message.GetString() ?? string.Empty;
                    }

                    if (root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                    {
                        return detail.GetString() ?? string.Empty;
                    }

                    if (root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                    {
                        return title.GetString() ?? string.Empty;
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return body.Trim();
    }

    private static bool IsNonApiResponse(PathString path)
    {
        return path.StartsWithSegments("/swagger") ||
               path.StartsWithSegments("/favicon.ico");
    }
}
