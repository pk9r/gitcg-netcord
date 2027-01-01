using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Engine;

public sealed record MatchStepResult(
    bool Succeeded,
    GameState State,
    IReadOnlyList<MatchEvent> EmittedEvents,
    string? ErrorCode = null,
    string? ErrorMessage = null
)
{
    public static MatchStepResult Success(GameState state, IReadOnlyList<MatchEvent> emittedEvents) =>
        new(true, state, emittedEvents);

    public static MatchStepResult Failure(GameState state, string errorCode, string errorMessage) =>
        new(false, state, [], errorCode, errorMessage);
}
