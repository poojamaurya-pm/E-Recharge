namespace E_Recharge.Exceptions;

/// <summary>Login failed because of invalid credentials or an inactive account (HTTP 401).</summary>
public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message) : base(message, 401) { }
}
