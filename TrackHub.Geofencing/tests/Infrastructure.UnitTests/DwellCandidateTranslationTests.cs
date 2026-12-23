using Microsoft.EntityFrameworkCore;
using Npgsql;
using TrackHub.Geofencing.Infrastructure.Readers;

namespace TrackHub.Geofencing.Infrastructure.UnitTests;

public class DwellCandidateTranslationTests
{
    // EF translates before it connects, so reaching the connection failure proves the SQL was built.
    [Test]
    public async Task The_candidate_query_translates_to_sql()
    {
        await using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=1", o => o.UseNetTopologySuite()).Options);

        var failure = await Assert.CatchAsync(() => new GeofenceEventReader(context).GetDwellAlertCandidatesAsync(CancellationToken.None));

        Assert.That(failure is NpgsqlException || failure!.InnerException is NpgsqlException, Is.True, failure!.ToString());
    }
}
