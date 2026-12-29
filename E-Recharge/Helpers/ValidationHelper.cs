using E_Recharge.Exceptions;

namespace E_Recharge.Helpers;

/// <summary>Reusable input cleaning and validation helpers.</summary>
public static class ValidationHelper
{
    /// <summary>Trims text; null becomes an empty string.</summary>
    public static string CleanText(string? value)
        => value?.Trim() ?? string.Empty;

    /// <summary>Trims and upper-cases text (used for meter numbers).</summary>
    public static string CleanUpper(string? value)
        => value?.Trim().ToUpperInvariant() ?? string.Empty;

    /// <summary>Trims and lower-cases an email address.</summary>
    public static string CleanEmail(string? value)
        => value?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Mobile number must contain at least 10 digits and only digits.</summary>
    public static void ValidateMobileNumber(string mobileNumber)
    {
        if (mobileNumber.Length < 10 || !mobileNumber.All(char.IsDigit))
            throw new BadRequestException("Mobile number must contain at least 10 digits.");
    }

    /// <summary>Password must be at least 6 characters long.</summary>
    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            throw new BadRequestException("Password must be at least 6 characters.");
    }
}
