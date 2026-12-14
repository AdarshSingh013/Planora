using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;

namespace TaskFlow.Tests;

public class TaskFlowDbContextTests
{
    [Fact]
    public async Task DbContext_CanInitializeAndConnect_WithSqliteInMemory()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<TaskFlowDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new TaskFlowDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var canConnect = await dbContext.Database.CanConnectAsync();
        Assert.True(canConnect);
    }
}
