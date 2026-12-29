namespace E_Recharge.Exceptions;

/// <summary>Invalid input or business rule violation (HTTP 400).</summary>
public class BadRequestException : AppException
{
    public BadRequestException(string message) : base(message, 400) { }
}
