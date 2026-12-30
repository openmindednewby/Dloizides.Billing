using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Billing.EntityFrameworkCore.Tests.Infrastructure;

public static class BillingSchema
{
    public const string Repo = "billing";

    private const string OfflineConnectionString = "Host=localhost";

    private static readonly Lazy<string> MigrationScript = new(GenerateScript);

    public static string Script => MigrationScript.Value;

    public static PostgresTemplate TemplateOn(string adminConnectionString) =>
        new(adminConnectionString, Repo, Script, MigrateAsync);

    public static async Task MigrateAsync(string connectionString)
    {
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();
    }

    public static BillingDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<BillingDbContext>().UseNpgsql(connectionString).Options);

    private static string GenerateScript()
    {
        using var context = CreateContext(OfflineConnectionString);
        return context.GetService<IMigrator>().GenerateScript();
    }
}
