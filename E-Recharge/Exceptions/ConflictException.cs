namespace E_Recharge.Exceptions;

/// <summary>Duplicate unique value such as email or meter number (HTTP 409).</summary>
public class ConflictException : AppException
{
    public ConflictException(string message) : base(message, 409) { }
}
