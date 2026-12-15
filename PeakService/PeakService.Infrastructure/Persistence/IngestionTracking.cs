using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using PeakService.Application.Abstractions;
using PeakService.Domain.PeakIngestionRuns;

namespace PeakService.Infrastructure.Persistence;

internal sealed class IngestionTracking(PeakDbContext context) : IIngestionTracking
{
    public void ForgetPersisted()
    {
        foreach (EntityEntry entry in context.ChangeTracker.Entries().Where(IsPersistedCatalogue).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private static bool IsPersistedCatalogue(EntityEntry entry) =>
        entry.State == EntityState.Unchanged && entry.Entity is not PeakIngestionRun;
}
