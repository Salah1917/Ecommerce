using System.ComponentModel.DataAnnotations;

namespace AuthService.Api.Contracts;

/// <summary>
/// Enforces the account password policy: at least 8 characters, one uppercase
/// letter, and one special (non-alphanumeric) character.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PasswordPolicyAttribute : ValidationAttribute
{
    public const string PolicyMessage =
        "Password must be at least 8 characters and include at least one uppercase letter and one special character.";

    public override bool IsValid(object? value)
    {
        if (value is not string password || string.IsNullOrEmpty(password))
        {
            return false;
        }

        return password.Length >= 8
            && password.Any(char.IsUpper)
            && password.Any(character => !char.IsLetterOrDigit(character));
    }

    public override string FormatErrorMessage(string name) => PolicyMessage;
}
