using Npgsql;

namespace EShop.Data;

public static class PostgresConnectionString
{
    public static string FromConfiguration(IConfiguration configuration)
    {
        var databaseUrl = configuration["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(databaseUrl))
        {
            return FromUrl(databaseUrl);
        }

        return configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Configure DATABASE_URL or ConnectionStrings:DefaultConnection.");
    }

    public static string FromUrl(string databaseUrl)
    {
        if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var databaseUri) ||
            (databaseUri.Scheme != "postgresql" && databaseUri.Scheme != "postgres"))
        {
            throw new InvalidOperationException(
                "DATABASE_URL must be a valid PostgreSQL connection URL.");
        }

        var credentials = databaseUri.UserInfo.Split(':', 2);
        var databaseName = Uri.UnescapeDataString(databaseUri.AbsolutePath.TrimStart('/'));
        if (credentials.Length != 2 || string.IsNullOrWhiteSpace(databaseName))
        {
            throw new InvalidOperationException(
                "DATABASE_URL must include a database name, username, and password.");
        }

        var sslMode = SslMode.Prefer;
        foreach (var parameter in databaseUri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = parameter.Split('=', 2);
            if (parts.Length == 2 &&
                Uri.UnescapeDataString(parts[0]).Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                if (!Enum.TryParse(
                        Uri.UnescapeDataString(parts[1]),
                        ignoreCase: true,
                        out sslMode))
                {
                    throw new InvalidOperationException(
                        "DATABASE_URL contains an unsupported sslmode value.");
                }

                break;
            }
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = databaseUri.Host,
            Port = databaseUri.Port > 0 ? databaseUri.Port : 5432,
            Database = databaseName,
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials[1]),
            SslMode = sslMode
        }.ConnectionString;
    }
}
