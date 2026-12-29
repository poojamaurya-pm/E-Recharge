namespace E_Recharge.Exceptions;

/// <summary>Base exception for expected business errors handled by ExceptionHandlingMiddleware.</summary>
public class AppException : Exception
{
    public int StatusCode { get; }

    public AppException(string message, int statusCode) : base(message)
    {
        StatusCode = statusCode;
    }
}
