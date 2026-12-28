using Microsoft.Extensions.Options;
using Npgsql;

namespace ZubeClaim.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string ConnectionStringName = "ZubeClaim";

    public string? ConnectionString { get; set; }
}

/// <summary>
/// Checks required settings once, at startup. Messages name the setting but never repeat its value,
/// because the value contains a password.
/// </summary>
public sealed class DatabaseOptionsValidator : IValidateOptions<DatabaseOptions>
{
    private const string Setting = "ConnectionStrings:" + DatabaseOptions.ConnectionStringName;

    private static readonly string[] AdministratorNames = ["postgres", "zubeclaim_admin"];

    public ValidateOptionsResult Validate(string? name, DatabaseOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return ValidateOptionsResult.Fail($"Required setting '{Setting}' is missing.");
        }

        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(options.ConnectionString);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // The original exception can repeat part of the connection string, so it is not kept.
            return ValidateOptionsResult.Fail($"Required setting '{Setting}' is not a valid connection string.");
        }

        List<string> failures = [];
        Require(settings.Host, "Host");
        Require(settings.Database, "Database");
        Require(settings.Username, "Username");
        Require(settings.Password, "Password");

        if (AdministratorNames.Contains(settings.Username, StringComparer.OrdinalIgnoreCase))
        {
            failures.Add($"Setting '{Setting}' must not use a database administrator account.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);

        void Require(string? value, string part)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                failures.Add($"Required setting '{Setting}' has no {part}.");
            }
        }
    }
}
