namespace TaskFlow.Api.Data;

/// <summary>
/// Environment-driven configuration for seeding the initial administrator account.
/// </summary>
public sealed class AdminSeedOptions
{
    public const string SectionName = "SeedAdmin";

    public string FullName { get; set; } = "System Administrator";

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
