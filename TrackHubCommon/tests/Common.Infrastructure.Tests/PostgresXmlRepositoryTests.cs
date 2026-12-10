using System.Xml.Linq;
using Common.Infrastructure.DataProtection;
using Common.Testing;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace Common.Infrastructure.Tests;

public class PostgresXmlRepositoryTests
{
    [Fact]
    public async Task Elements_round_trip_and_the_table_is_created_on_first_use()
    {
        await using var database = await ThrowawayDatabase.CreateAsync("dataprotection_tests", TestContext.Current.CancellationToken);
        Assert.SkipWhen(database is null, ThrowawayDatabase.Unavailable);
        var repository = new PostgresXmlRepository(database.ConnectionString);
        repository.StoreElement(new XElement("key", new XAttribute("id", "1")), "key-1");
        repository.StoreElement(new XElement("revocation"), null!);

        var stored = new PostgresXmlRepository(database.ConnectionString).GetAllElements();

        stored.Select(e => e.Name.LocalName).Should().Equal("key", "revocation");
        stored.First().Attribute("id")!.Value.Should().Be("1");
    }

    [Fact]
    public async Task A_payload_protected_by_one_process_is_readable_by_the_next()
    {
        await using var database = await ThrowawayDatabase.CreateAsync("dataprotection_tests", TestContext.Current.CancellationToken);
        Assert.SkipWhen(database is null, ThrowawayDatabase.Unavailable);
        var protectedText = Protector(database.ConnectionString).Protect("hello");

        Protector(database.ConnectionString).Unprotect(protectedText).Should().Be("hello");
    }

    // Each call is a fresh container: a new process reading the same key ring.
    private static IDataProtector Protector(string connection)
    {
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName("tests");
        services.Configure<KeyManagementOptions>(options => options.XmlRepository = new PostgresXmlRepository(connection));
        return services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>().CreateProtector("round-trip");
    }
}
