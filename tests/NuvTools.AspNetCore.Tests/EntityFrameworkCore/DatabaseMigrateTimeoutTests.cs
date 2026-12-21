using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NuvTools.AspNetCore.EntityFrameworkCore.Extensions;

namespace NuvTools.AspNetCore.Tests.EntityFrameworkCore;

/// <summary>A context of its own, so its broken migration never reaches <see cref="MigrationTestContext"/>.</summary>
public sealed class FailingMigrationContext(DbContextOptions<FailingMigrationContext> options) : DbContext(options);

[DbContext(typeof(FailingMigrationContext))]
[Migration("20260101000000_Broken")]
public sealed class BrokenMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("THIS IS NOT SQL");

    protected override void Down(MigrationBuilder migrationBuilder) { }
}

/// <summary>Records the timeout of every command the context sends.</summary>
public sealed class TimeoutRecorder : DbCommandInterceptor
{
    public List<int> Timeouts { get; } = [];

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Timeouts.Add(command.CommandTimeout);
        return result;
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Timeouts.Add(command.CommandTimeout);
        return result;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Timeouts.Add(command.CommandTimeout);
        return result;
    }
}

[TestFixture]
public class DatabaseMigrateTimeoutTests
{
    private SqliteConnection _connection = null!;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    [TearDown]
    public void TearDown() => _connection.Dispose();

    private static ApplicationBuilder App<TContext>(TContext context) where TContext : DbContext
    {
        var services = new ServiceCollection().AddSingleton(context).BuildServiceProvider();
        return new ApplicationBuilder(services);
    }

    [Test]
    public void Timeout_AppliesToTheMigrationCommands()
    {
        var recorder = new TimeoutRecorder();
        var context = new MigrationTestContext(new DbContextOptionsBuilder<MigrationTestContext>()
            .UseSqlite(_connection, o => o.CommandTimeout(30)).AddInterceptors(recorder).Options);

        App(context).DatabaseMigrate<MigrationTestContext>(TimeSpan.FromMinutes(7));

        Assert.That(recorder.Timeouts, Is.Not.Empty);
        Assert.That(recorder.Timeouts, Is.All.EqualTo(420));
        Assert.That(context.Database.GetCommandTimeout(), Is.EqualTo(30));
    }

    [Test]
    public void NoTimeout_LeavesTheContextTimeout()
    {
        var recorder = new TimeoutRecorder();
        var context = new MigrationTestContext(new DbContextOptionsBuilder<MigrationTestContext>()
            .UseSqlite(_connection, o => o.CommandTimeout(45)).AddInterceptors(recorder).Options);

        App(context).DatabaseMigrate<MigrationTestContext>();

        Assert.That(recorder.Timeouts, Is.All.EqualTo(45));
        Assert.That(context.Database.GetCommandTimeout(), Is.EqualTo(45));
    }

    [Test]
    public void FailedMigration_Throws_AndStillRestoresTheTimeout()
    {
        var context = new FailingMigrationContext(new DbContextOptionsBuilder<FailingMigrationContext>()
            .UseSqlite(_connection, o => o.CommandTimeout(15)).Options);

        Assert.That(() => App(context).DatabaseMigrate<FailingMigrationContext>(TimeSpan.FromMinutes(1)), Throws.InstanceOf<SqliteException>());
        Assert.That(context.Database.GetCommandTimeout(), Is.EqualTo(15));
    }

    [Test]
    public void FailedMigration_WithoutTimeout_Throws()
    {
        var context = new FailingMigrationContext(new DbContextOptionsBuilder<FailingMigrationContext>().UseSqlite(_connection).Options);

        Assert.That(() => App(context).DatabaseMigrate<FailingMigrationContext>(), Throws.InstanceOf<SqliteException>());
    }

    [Test]
    public void ContextNotRegistered_ReturnsTheApp()
    {
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());

        Assert.That(app.DatabaseMigrate<MigrationTestContext>(TimeSpan.FromSeconds(1)), Is.SameAs(app));
    }

    [Test]
    public void ScopedContext_MigrationIsRecordedInTheHistory()
    {
        using var services = new ServiceCollection()
            .AddDbContext<MigrationTestContext>(o => o.UseSqlite(_connection))
            .BuildServiceProvider();

        new ApplicationBuilder(services).DatabaseMigrate<MigrationTestContext>();

        using var scope = services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<MigrationTestContext>().Database;
        Assert.That(database.GetAppliedMigrations(), Is.EqualTo(new[] { "20260101000000_CreateItems" }));
        Assert.That(database.GetPendingMigrations(), Is.Empty);
    }
}
