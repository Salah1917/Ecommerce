namespace Ecommerce.Contracts.Enums;

/// <summary>
/// Account lifecycle status owned by the Auth Service.
/// </summary>
public enum UserStatus
{
    Pending = 0,
    Active = 1,
    Suspended = 2,
    Banned = 3
}
