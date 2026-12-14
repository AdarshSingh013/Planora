using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos;

namespace TaskFlow.Tests;

public class HealthEndpointTests
{
    [Fact]
    public async Task GetApiHealth_ReturnsHealthy_WhenDatabaseIsConnected()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        using var factory = CreateFactoryWithSqlite(connection);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<HealthResponseDto>();
        Assert.NotNull(payload);
        Assert.Equal("Healthy", payload.ApiStatus);
        Assert.Equal("Healthy", payload.DatabaseStatus);
    }

    [Fact]
    public async Task GetReadinessHealth_ReturnsOk_WhenDatabaseIsConnected()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        using var factory = CreateFactoryWithSqlite(connection);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"Healthy\"", body);
    }

    [Fact]
    public async Task GetHealthEndpoints_ReportUnhealthyDatabase_WhenConnectionStringIsEmpty()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var apiResponse = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
        var payload = await apiResponse.Content.ReadFromJsonAsync<HealthResponseDto>();
        Assert.NotNull(payload);
        Assert.Equal("Healthy", payload.ApiStatus);
        Assert.Equal("Unhealthy", payload.DatabaseStatus);

        var readinessResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readinessResponse.StatusCode);
    }

    [Fact]
    public async Task GetApiHealth_IncludesCorsHeader_ForAngularDevOrigin()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Contains("http://localhost:4200", values);
    }

    private static WebApplicationFactory<Program> CreateFactoryWithSqlite(SqliteConnection connection)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<TaskFlowDbContext>>();
                services.RemoveAll<DbContextOptions<TaskFlowDbContext>>();
                services.AddDbContext<TaskFlowDbContext>(options => options.UseSqlite(connection));
            });
        });
    }
}
