using TaskFlow.Api.Data;

namespace TaskFlow.Tests;

public class PostgresConnectionStringHelperTests
{
    [Fact]
    public void Normalize_ConvertsPostgresqlUriWithQueryParams()
    {
        const string input = "postgresql://neondb_owner:secret%21pass@ep-cool-sky.us-east-2.aws.neon.tech:5432/neondb?sslmode=require&channel_binding=require";

        var normalized = PostgresConnectionStringHelper.Normalize(input);

        Assert.Contains("Host=ep-cool-sky.us-east-2.aws.neon.tech", normalized);
        Assert.Contains("Port=5432", normalized);
        Assert.Contains("Database=neondb", normalized);
        Assert.Contains("Username=neondb_owner", normalized);
        Assert.Contains("Password=secret!pass", normalized);
        Assert.Contains("SSL Mode=Require", normalized);
    }

    [Fact]
    public void Normalize_PreservesKeyValueConnectionString()
    {
        const string input = "Host=localhost;Port=5432;Database=TaskFlowDb;Username=postgres;Password=secret";

        var normalized = PostgresConnectionStringHelper.Normalize(input);

        Assert.Equal(input, normalized);
    }

    [Fact]
    public void Normalize_ReturnsEmpty_ForWhitespace()
    {
        Assert.Equal(string.Empty, PostgresConnectionStringHelper.Normalize("   "));
        Assert.Equal(string.Empty, PostgresConnectionStringHelper.Normalize(null));
    }
}
