namespace AisleBee.WebApi.DTOs;

// Unified success wrapper
public class ApiResponse<T>
{
    public bool Status { get; set; }
    public T? Payload { get; set; }
}

// Unified Error wrapper
public class ApiErrorResponse
{
    public bool Status { get; set; }
    public string Message { get; set; } = string.Empty;
}
