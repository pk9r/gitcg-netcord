using System.Security.Cryptography;
using System.Text;
using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public sealed record OperatorUnlockResult(
    bool Succeeded,
    bool IsLockedOut,
    DateTimeOffset? LockoutUntilUtc,
    string? ErrorMessage
);

/// <summary>
/// Scoped per-circuit operator token verification service.
/// Fails closed when <see cref="MatchRecorderOptions.OperatorToken"/> is empty/unset,
/// compares SHA-256 digests in constant time, never logs token values, and throttles brute-force attempts.
/// </summary>
public sealed class MatchRecorderOperatorAuthService(
    IOptions<MatchRecorderOptions> options,
    TimeProvider? timeProvider = null
)
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private int _failedAttempts;
    private DateTimeOffset? _lockoutUntilUtc;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.OperatorToken);

    public bool IsUnlocked { get; private set; }

    public DateTimeOffset? LockoutUntilUtc =>
        _lockoutUntilUtc.HasValue && _lockoutUntilUtc.Value > _time.GetUtcNow()
            ? _lockoutUntilUtc
            : null;

    public OperatorUnlockResult TryUnlock(string? candidateToken)
    {
        var now = _time.GetUtcNow();

        if (_lockoutUntilUtc.HasValue)
        {
            if (_lockoutUntilUtc.Value > now)
            {
                return new OperatorUnlockResult(false, true, _lockoutUntilUtc, "Too many failed attempts. Try again later.");
            }

            _lockoutUntilUtc = null;
            _failedAttempts = 0;
        }

        var configured = options.Value.OperatorToken;
        if (string.IsNullOrWhiteSpace(configured))
        {
            IsUnlocked = false;
            return new OperatorUnlockResult(false, false, null, "Operator token is not configured on this server.");
        }

        if (string.IsNullOrWhiteSpace(candidateToken))
        {
            return RecordFailure(now, "Operator token is required.");
        }

        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(configured.Trim()));
        var candidateHash = SHA256.HashData(Encoding.UTF8.GetBytes(candidateToken.Trim()));

        if (CryptographicOperations.FixedTimeEquals(expectedHash, candidateHash))
        {
            _failedAttempts = 0;
            _lockoutUntilUtc = null;
            IsUnlocked = true;
            return new OperatorUnlockResult(true, false, null, null);
        }

        return RecordFailure(now, "Invalid operator token.");
    }

    public void Lock()
    {
        IsUnlocked = false;
    }

    private OperatorUnlockResult RecordFailure(DateTimeOffset now, string message)
    {
        IsUnlocked = false;
        _failedAttempts++;

        if (_failedAttempts >= options.Value.MaxFailedTokenAttempts)
        {
            _lockoutUntilUtc = now.AddMinutes(options.Value.TokenLockoutMinutes);
            return new OperatorUnlockResult(false, true, _lockoutUntilUtc, "Too many failed attempts. Temporarily locked out.");
        }

        return new OperatorUnlockResult(false, false, null, message);
    }
}
