using GitcgEngine.Commands;
using GitcgEngine.Serialization;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

/// <summary>
/// Scoped per-circuit draft handoff between /matches/new and /matches/record.
/// </summary>
public sealed class MatchDraftState
{
    public string Title { get; set; } = string.Empty;
    public string Player1Name { get; set; } = "Player 1";
    public string Player2Name { get; set; } = "Player 2";
    public string? Player1SharingCode { get; set; }
    public string? Player2SharingCode { get; set; }
    public List<MatchCommand> PendingCommands { get; set; } = [];
    public MatchTranscriptDocument? PendingImport { get; set; }

    public void Clear()
    {
        Title = string.Empty;
        Player1Name = "Player 1";
        Player2Name = "Player 2";
        Player1SharingCode = null;
        Player2SharingCode = null;
        PendingCommands.Clear();
        PendingImport = null;
    }
}
