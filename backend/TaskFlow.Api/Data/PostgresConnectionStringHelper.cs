using Npgsql;

namespace TaskFlow.Api.Data;

/// <summary>
/// Normalizes PostgreSQL connection strings so both ADO.NET key-value pairs and
/// cloud-style postgres:// or postgresql:// URIs (Neon, Supabase, Render) work seamlessly.
/// </summary>
public static class PostgresConnectionStringHelper
{
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return trimmed;
        }

        var userParts = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = userParts.Length > 0 ? Uri.UnescapeDataString(userParts[0]) : string.Empty,
            Password = userParts.Length > 1 ? Uri.UnescapeDataString(userParts[1]) : string.Empty,
            SslMode = SslMode.Prefer
        };

        var query = uri.Query.TrimStart('?');
        if (!string.IsNullOrEmpty(query))
        {
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
                var value = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;

                if (key == "sslmode" && Enum.TryParse<SslMode>(value.Replace("-", string.Empty), true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
            }
        }

        return builder.ConnectionString;
    }
}
