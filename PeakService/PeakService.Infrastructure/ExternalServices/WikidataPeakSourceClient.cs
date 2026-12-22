using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeakService.Application.Abstractions;
using PeakService.Domain.Peaks;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed class WikidataPeakSourceClient(
    HttpClient httpClient,
    IOptions<IngestionOptions> options,
    SourceRecordEnricher enricher,
    ILogger<WikidataPeakSourceClient> logger)
    : IPeakSourceClient
{
    private readonly SparqlEndpoint _endpoint = new(httpClient);
    private readonly PeakNameResolver _names = new(new SparqlEndpoint(httpClient), options.Value);

    public async IAsyncEnumerable<PeakSourcePartition> StreamAsync(
        PeakSourceCursor cursor,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        SweepState state = new(options.Value, cursor);

        await foreach (PeakSourcePartition partition in
            SweepAsync(CatalogSlicePlan.Build(state.Settings, cursor), state, cancellationToken))
        {
            yield return partition;
        }

        if (state.Deferred.Count == 0 || state.ReachedLimit)
        {
            yield break;
        }

        List<ICatalogSlice> retried = state.StartFinalPass();

        await Task.Delay(state.Settings.DeferredRetryDelay, cancellationToken);

        await foreach (PeakSourcePartition partition in SweepAsync(retried, state, cancellationToken))
        {
            yield return partition;
        }
    }

    private async IAsyncEnumerable<PeakSourcePartition> SweepAsync(
        IReadOnlyList<ICatalogSlice> slices,
        SweepState state,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Stack<ICatalogSlice> pending = new(slices.Reverse());

        while (pending.Count > 0)
        {
            ICatalogSlice slice = pending.Pop();
            SliceResult result = await LoadAsync(slice, state, cancellationToken);

            if (result.IsFailed && Reschedule(slice, result, state, pending))
            {
                continue;
            }

            yield return result.Partition;

            if (state.ReachedLimit)
            {
                yield break;
            }

            await Task.Delay(state.Settings.DelayBetweenRequests, cancellationToken);
        }
    }

    private async Task<SliceResult> LoadAsync(
        ICatalogSlice slice,
        SweepState state,
        CancellationToken cancellationToken)
    {
        SparqlOutcome outcome = await _endpoint.ExecuteAsync(
            WikidataSparqlQuery.BuildCatalog(state.Settings, state.Cursor, slice), cancellationToken);

        return outcome.IsFailed
            ? new SliceResult(
                PeakSourcePartition.Failed($"{slice} could not be loaded. {outcome.FailureReason}"),
                outcome.IsRetriable)
            : await AcceptAsync(outcome, state, cancellationToken);
    }

    private static bool Reschedule(
        ICatalogSlice slice,
        SliceResult result,
        SweepState state,
        Stack<ICatalogSlice> pending) =>
        result.IsRetriable
        && ((result.IsSplittable && TrySplit(slice, state.Settings, pending)) || state.TryDefer(slice));

    private static bool TrySplit(ICatalogSlice slice, IngestionOptions settings, Stack<ICatalogSlice> pending)
    {
        IReadOnlyList<ICatalogSlice> parts = slice.Split(settings);

        for (int index = parts.Count - 1; index >= 0; index--)
        {
            pending.Push(parts[index]);
        }

        return parts.Count > 0;
    }

    private async Task<SliceResult> AcceptAsync(
        SparqlOutcome outcome,
        SweepState state,
        CancellationToken cancellationToken)
    {
        List<PeakSourceRecord> records = Deduplicate(outcome.Bindings, state);
        SliceResult result = await EnrichAsync(records, cancellationToken);

        if (!result.IsFailed)
        {
            state.Commit(records);
        }

        return result;
    }

    private List<PeakSourceRecord> Deduplicate(
        IReadOnlyList<Dictionary<string, SparqlBinding>> bindings,
        SweepState state)
    {
        List<PeakSourceRecord> records = [];
        HashSet<string> batch = [];

        foreach (Dictionary<string, SparqlBinding> binding in bindings)
        {
            if (state.WouldReachLimit(batch.Count))
            {
                break;
            }

            if (SparqlBindingReader.ToRecord(binding, state.Settings.AllowedImageHosts) is { } record
                && !state.AlreadySeen(record.WikidataId)
                && batch.Add(record.WikidataId))
            {
                WarnIfImplausible(binding, record.WikidataId);
                records.Add(record);
            }
        }

        return records;
    }

    private void WarnIfImplausible(Dictionary<string, SparqlBinding> binding, string wikidataId)
    {
        if (SparqlBindingReader.ReadImplausibleAltitude(binding) is { } meters)
        {
            logger.LogWarning(
                "Discarded the elevation of {WikidataId}: {Meters} m is above {Maximum} m; it will be estimated from terrain",
                wikidataId,
                meters,
                PeakAltitude.MaxPlausibleMeters);
        }
    }

    private async Task<SliceResult> EnrichAsync(
        IReadOnlyList<PeakSourceRecord> records,
        CancellationToken cancellationToken)
    {
        NameResolution resolution = await _names.ResolveAsync(records, cancellationToken);

        if (resolution.IsFailed)
        {
            return new SliceResult(PeakSourcePartition.Failed(resolution.FailureReason!), resolution.IsRetriable);
        }

        PeakSourcePartition enriched = await enricher.EnrichAsync(resolution.Records, cancellationToken);

        return new SliceResult(enriched, IsRetriable: enriched.IsFailed, IsSplittable: false);
    }

    private sealed record SliceResult(PeakSourcePartition Partition, bool IsRetriable, bool IsSplittable = true)
    {
        public bool IsFailed => Partition.IsFailed;
    }
}
