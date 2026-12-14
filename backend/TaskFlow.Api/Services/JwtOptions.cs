namespace TaskFlow.Api.Services;

/// <summary>
/// Configuration options for JWT bearer authentication.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = "TaskFlow.Api";

    public string Audience { get; set; } = "TaskFlow.Web";

    public int ExpirationMinutes { get; set; } = 60;
}
