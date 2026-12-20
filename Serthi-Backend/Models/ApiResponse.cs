namespace Sarthi.Models;

public sealed class ApiResponse
{
    public int StatusCode { get; init; }

    public object? Data { get; init; }

    public string? ErrorMessage { get; init; }
}
