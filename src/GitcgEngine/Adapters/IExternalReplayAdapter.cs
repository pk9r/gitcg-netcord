using GitcgEngine.Serialization;

namespace GitcgEngine.Adapters;

/// <summary>
/// Seam for external replay format adapters (e.g., future piovium/genius-invokation import/export)
/// without coupling core engine types to external schemas or licenses.
/// </summary>
public interface IExternalReplayAdapter
{
    string FormatName { get; }

    bool CanImport(ReadOnlySpan<char> payload);

    MatchTranscriptDocument Import(string payload);

    string Export(MatchTranscriptDocument document);
}

public sealed class ExternalReplayAdapterRegistry
{
    private readonly List<IExternalReplayAdapter> _adapters = [];

    public IReadOnlyList<IExternalReplayAdapter> Adapters => _adapters.AsReadOnly();

    public ExternalReplayAdapterRegistry Register(IExternalReplayAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        _adapters.RemoveAll(a => string.Equals(a.FormatName, adapter.FormatName, StringComparison.OrdinalIgnoreCase));
        _adapters.Add(adapter);
        return this;
    }

    public IExternalReplayAdapter? GetByName(string formatName) =>
        _adapters.FirstOrDefault(a => string.Equals(a.FormatName, formatName, StringComparison.OrdinalIgnoreCase));

    public IExternalReplayAdapter? FindImportAdapter(ReadOnlySpan<char> payload)
    {
        foreach (var adapter in _adapters)
        {
            if (adapter.CanImport(payload))
            {
                return adapter;
            }
        }

        return null;
    }
}
