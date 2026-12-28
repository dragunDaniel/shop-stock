using DotNet.Testcontainers.Configurations;
using ShopStock.Tests;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace ShopStock.Tests;

/// <summary>One real SQL Server in Docker for all the tests.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container;

    public SqlServerFixture()
    {
        // The fixture removes its own container, so the extra cleanup image is not needed.
        TestcontainersSettings.ResourceReaperEnabled = false;
        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
    }

    public string NewDatabase() =>
        _container.GetConnectionString().Replace("Database=master", $"Database=Shop_{Guid.NewGuid():N}");

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
