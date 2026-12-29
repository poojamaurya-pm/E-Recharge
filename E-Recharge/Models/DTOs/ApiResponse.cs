namespace E_Recharge.Models.DTOs;

/// <summary>Standard response envelope used by every API endpoint (success and error).</summary>
public class ApiResponse
{
    public string Message { get; set; } = string.Empty;
    public string? Error { get; set; }
    public int Code { get; set; }
    public object? Data { get; set; }

    /// <summary>Success response: error is null, data holds the payload.&lt;/summary&gt;
    public static ApiResponse Success(object? data, string message, int code = 200) => new()
    {
        Message = message,
        Error = null,
        Code = code,
        Data = data
    };

    /// <summary>
    /// Error response: data is null. When message/error are omitted, a default text for the
    /// HTTP status code is used (so even framework 404/405/415 responses have the same shape).
    /// &lt;/summary&gt;
    public static ApiResponse Fail(int code, string? message = null, string? error = null)
    {
        string defaultMessage = DefaultMessageFor(code);
        string resolvedMessage = message ?? defaultMessage;

        return new ApiResponse
        {
            Message = resolvedMessage,
            Error = error ?? resolvedMessage,
            Code = code,
            Data = null
        };
    }

    private static string DefaultMessageFor(int code) => code switch
    {
        StatusCodes.Status400BadRequest => "Bad request.",
        StatusCodes.Status401Unauthorized => "Unauthorized.",
        StatusCodes.Status403Forbidden => "Forbidden.",
        StatusCodes.Status404NotFound => "Resource not found.",
        StatusCodes.Status405MethodNotAllowed => "Method not allowed.",
        StatusCodes.Status409Conflict => "Conflict.",
        StatusCodes.Status415UnsupportedMediaType => "Unsupported media type.",
        >= 500 => "Server error.",
        _ => "Request failed."
    };
}
