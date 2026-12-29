namespace E_Recharge.Exceptions;

/// <summary>Requested record does not exist (HTTP 404).</summary>
public class NotFoundException : AppException
{
    public NotFoundException(string message) : base(message, 404) { }
}
