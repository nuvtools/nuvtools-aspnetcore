using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NuvTools.AspNetCore.EntityFrameworkCore.Extensions;

namespace NuvTools.AspNetCore.Tests.EntityFrameworkCore;

/// <summary>The model is empty on purpose, so the hand-written migration needs no model snapshot.</summary>
public sealed class MigrationTestContext(DbContextOptions<MigrationTestContext> options) : DbContext(options);

// A real migration: EF Core 11 fails Migrate() when an assembly has none (MigrationsNotFound).
[DbContext(typeof(MigrationTestContext))]
[Migration("20260101000000_CreateItems")]
public sealed class CreateItemsMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable("Items", t => new { Id = t.Column<int>() }, constraints: t => t.PrimaryKey("PK_Items", x => x.Id));

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("Items");
}

[TestFixture]
public class ApplicationBuilderExtensionsTests
{
    private SqliteConnection _connection = null!;

    [SetUp]
    public void SetUp()
    {
        // One open in-memory connection lives for the whole test, so the database survives scopes.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    [TearDown]
    public void TearDown() => _connection.Dispose();

    private static ApplicationBuilder CreateApp(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        configure?.Invoke(services);
        return new ApplicationBuilder(services.BuildServiceProvider());
    }

    private bool Migrated() => TableExists("__EFMigrationsHistory") && TableExists("Items");

    private bool TableExists(string name)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name=$name";
        command.Parameters.AddWithValue("$name", name);
        return (long)command.ExecuteScalar()! == 1;
    }

    [Test]
    public void DatabaseMigrate_AppliesMigrations()
    {
        var app = CreateApp(s => s.AddDbContext<MigrationTestContext>(o => o.UseSqlite(_connection)));

        var result = app.DatabaseMigrate<MigrationTestContext>();

        Assert.That(result, Is.SameAs(app));
        Assert.That(Migrated(), Is.True);
    }

    [Test]
    public void DatabaseMigrate_RunTwice_IsIdempotent()
    {
        var app = CreateApp(s => s.AddDbContext<MigrationTestContext>(o => o.UseSqlite(_connection)));

        app.DatabaseMigrate<MigrationTestContext>();

        Assert.That(() => app.DatabaseMigrate<MigrationTestContext>(), Throws.Nothing);
    }

    [Test]
    public void DatabaseMigrate_ContextNotRegistered_DoesNothing()
    {
        var app = CreateApp();

        Assert.That(() => app.DatabaseMigrate<MigrationTestContext>(), Throws.Nothing);
        Assert.That(TableExists("__EFMigrationsHistory"), Is.False);
    }

    [TestCase(null)]
    [TestCase(30)]
    public void DatabaseMigrate_RestoresOriginalCommandTimeout(int? original)
    {
        // A singleton context so the test can look at it after the scope is gone.
        var context = new MigrationTestContext(new DbContextOptionsBuilder<MigrationTestContext>()
            .UseSqlite(_connection, o => o.CommandTimeout(original)).Options);
        var app = CreateApp(s => s.AddSingleton(context));

        app.DatabaseMigrate<MigrationTestContext>(TimeSpan.FromMinutes(5));

        Assert.That(context.Database.GetCommandTimeout(), Is.EqualTo(original));
        Assert.That(Migrated(), Is.True);
    }
}
