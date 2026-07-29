namespace ToggleVault.WebApi.DTOs;

// Unified success wrapper
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Payload { get; set; }
}

// Unified Error wrapper
public class ApiErrorResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}
