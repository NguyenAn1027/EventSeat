using Npgsql;

namespace EventSeat.Web.Data;

public static class DatabaseConfiguration
{
    public static string GetConnectionString(IConfiguration configuration)
    {
        var supplied = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(supplied)) return supplied;

        // Compose passes fields separately so punctuation in passwords is never parsed as settings.
        string Required(string name) => !string.IsNullOrWhiteSpace(configuration[$"Database:{name}"])
            ? configuration[$"Database:{name}"]!
            : throw new InvalidOperationException($"Configure ConnectionStrings:DefaultConnection or Database:{name}.");
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = Required("Host"), Database = Required("Name"),
            Username = Required("Username"), Password = Required("Password")
        };
        return builder.ConnectionString;
    }
}
