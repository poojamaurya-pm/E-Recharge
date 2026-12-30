namespace E_Recharge.Exceptions;

/// <summary>The logged-in user does not have permission to access this resource (HTTP 403).</summary>
public class ForbiddenException : AppException
{
    public ForbiddenException(string message) : base(message, 403) { }
}
