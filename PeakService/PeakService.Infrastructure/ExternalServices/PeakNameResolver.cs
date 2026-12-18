using PeakService.Application.Abstractions;
using PeakService.Domain.Peaks;

namespace PeakService.Infrastructure.ExternalServices;

internal sealed class PeakNameResolver(SparqlEndpoint endpoint, IngestionOptions settings)
{
    public async Task<NameResolution> ResolveAsync(
        IReadOnlyList<PeakSourceRecord> records,
        CancellationToken cancellationToken)
    {
        NameLookup names = await LookupAsync(
            records, batch => WikidataSparqlQuery.BuildNames(settings, batch), cancellationToken);

        if (names.Failure is { } failure)
        {
            return failure;
        }

        List<PeakSourceRecord> named = [.. records.Select(record => Attach(record, names.Drafts))];

        return await FallBackToAnyLabelAsync(named, cancellationToken);
    }

    private async Task<NameResolution> FallBackToAnyLabelAsync(
        List<PeakSourceRecord> records,
        CancellationToken cancellationToken)
    {
        PeakSourceRecord[] unnamed = [.. records.Where(record => WikidataIdentifier.IsIdentifier(record.Name))];

        if (unnamed.Length == 0)
        {
            return NameResolution.Named(records);
        }

        NameLookup labels = await LookupAsync(unnamed, WikidataSparqlQuery.BuildAnyLabels, cancellationToken);

        return labels.Failure
            ?? NameResolution.Named([.. records.Select(record => WithAnyLabel(record, labels.Drafts))]);
    }

    private async Task<NameLookup> LookupAsync(
        IEnumerable<PeakSourceRecord> records,
        Func<string[], string> buildQuery,
        CancellationToken cancellationToken)
    {
        Dictionary<string, List<PeakNameDraft>> drafts = [];

        foreach (string[] batch in records.Select(record => record.WikidataId).Chunk(settings.NameBatchSize))
        {
            SparqlOutcome outcome = await endpoint.ExecuteAsync(buildQuery(batch), cancellationToken);

            if (outcome.IsFailed)
            {
                return new NameLookup(drafts, NameResolution.Failed(
                    $"Names for {batch.Length} peaks could not be loaded. {outcome.FailureReason}",
                    outcome.IsRetriable));
            }

            Collect(outcome.Bindings, drafts);
        }

        return new NameLookup(drafts, Failure: null);
    }

    private static void Collect(
        IReadOnlyList<Dictionary<string, SparqlBinding>> bindings,
        Dictionary<string, List<PeakNameDraft>> drafts)
    {
        foreach (Dictionary<string, SparqlBinding> binding in bindings)
        {
            if (SparqlBindingReader.ToNameDraft(binding) is { } entry)
            {
                drafts.TryAdd(entry.WikidataId, []);
                drafts[entry.WikidataId].Add(entry.Name);
            }
        }
    }

    private PeakSourceRecord Attach(PeakSourceRecord record, Dictionary<string, List<PeakNameDraft>> names)
    {
        if (!names.TryGetValue(record.WikidataId, out List<PeakNameDraft>? drafts))
        {
            return record;
        }

        string canonicalName = WikidataIdentifier.IsIdentifier(record.Name)
            ? BestName(drafts) ?? record.Name
            : record.Name;

        return record with
        {
            Name = canonicalName,
            AlternativeNames = Alternatives(drafts, canonicalName)
        };
    }

    private string? BestName(List<PeakNameDraft> drafts)
    {
        List<PeakNameDraft> candidates =
            [.. drafts.Where(draft => !WikidataIdentifier.IsIdentifier(draft.Name))];

        PeakNameDraft? best =
            candidates.Find(draft => draft.IsOfficial && SpeaksLanguage(draft))
            ?? candidates.Find(SpeaksLanguage)
            ?? candidates.Find(draft => draft.IsOfficial)
            ?? candidates.FirstOrDefault();

        return best?.Name;
    }

    private bool SpeaksLanguage(PeakNameDraft draft) =>
        string.Equals(draft.LanguageCode, settings.Language, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<PeakNameDraft> Alternatives(List<PeakNameDraft> drafts, string canonicalName) =>
    [
        .. drafts
            .Where(draft => !string.Equals(draft.Name, canonicalName, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(draft => (draft.LanguageCode, draft.Name))
    ];

    private static PeakSourceRecord WithAnyLabel(
        PeakSourceRecord record,
        Dictionary<string, List<PeakNameDraft>> labels) =>
        WikidataIdentifier.IsIdentifier(record.Name)
        && labels.TryGetValue(record.WikidataId, out List<PeakNameDraft>? drafts)
        && FirstReadable(drafts) is { } label
            ? record with { Name = label.Name }
            : record;

    private static PeakNameDraft? FirstReadable(List<PeakNameDraft> drafts) =>
        drafts
            .Where(draft => !WikidataIdentifier.IsIdentifier(draft.Name))
            .OrderBy(draft => draft.LanguageCode, StringComparer.Ordinal)
            .ThenBy(draft => draft.Name, StringComparer.Ordinal)
            .FirstOrDefault();

    private sealed record NameLookup(Dictionary<string, List<PeakNameDraft>> Drafts, NameResolution? Failure);
}

internal sealed record NameResolution(IReadOnlyList<PeakSourceRecord> Records, string? FailureReason, bool IsRetriable)
{
    public bool IsFailed => FailureReason is not null;

    public static NameResolution Named(IReadOnlyList<PeakSourceRecord> records) =>
        new(records, FailureReason: null, IsRetriable: false);

    public static NameResolution Failed(string reason, bool isRetriable) => new([], reason, isRetriable);
}
