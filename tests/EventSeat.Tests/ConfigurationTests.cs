using EventSeat.Web.Data;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace EventSeat.Tests;

public sealed class ConfigurationTests
{
    [Fact]
    public void DatabasePasswordCannotInjectConnectionSettings()
    {
        const string password = "example;Host=wrong;Password=\"quoted\"'";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Host"] = "db", ["Database:Name"] = "eventseat",
            ["Database:Username"] = "eventseat", ["Database:Password"] = password
        }).Build();
        var parsed = new NpgsqlConnectionStringBuilder(DatabaseConfiguration.GetConnectionString(config));
        Assert.Equal("db", parsed.Host);
        Assert.Equal(password, parsed.Password);
    }

    [Fact]
    public void ExplicitConnectionStringTakesPrecedence()
    {
        const string connection = "Host=localhost;Database=local;Username=local";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ConnectionStrings:DefaultConnection"] = connection, ["Database:Host"] = "ignored" }).Build();
        Assert.Equal(connection, DatabaseConfiguration.GetConnectionString(config));
    }

    [Fact]
    public void MissingDatabaseConfigurationFailsClearly() =>
        Assert.Throws<InvalidOperationException>(() => DatabaseConfiguration.GetConnectionString(new ConfigurationBuilder().Build()));
}
