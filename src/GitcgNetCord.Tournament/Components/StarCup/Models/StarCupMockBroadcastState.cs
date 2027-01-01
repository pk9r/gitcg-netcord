namespace GitcgNetCord.Tournament.Components.StarCup.Models;

/// <summary>
/// Process-wide in-memory broadcast state hub for standalone UI preview.
/// Synchronizes Producer Panel, Caster Room, and OBS Overlay across browser tabs.
/// Replaced by RedisTournamentStateBus after foundation PR #105 merges.
/// </summary>
public sealed class StarCupMockBroadcastState
{
    private readonly Lock _gate = new();
    private StarCupBroadcastSnapshot _snapshot = StarCupMockData.CreateInitialSnapshot();

    public event Action? OnChange;

    public StarCupBroadcastSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    public void SelectFeaturedMatch(string matchId) => Update(s => s with { FeaturedMatchId = matchId });

    public void SetLanguage(BroadcastLanguage language) => Update(s => s with { Language = language });

    public void SetOverlayCardList(bool show, PlayerSide? side = null) =>
        Update(s => s with
        {
            ShowCardListOnOverlay = show,
            CardListOverlaySide = side ?? s.CardListOverlaySide
        });

    public void SetCutoutPreviewMode(bool enabled) => Update(s => s with { CutoutPreviewMode = enabled });

    public void SetVdoEmbedUrl(string url) => Update(s => s with { VdoNinjaEmbedUrl = url.Trim() });

    public void SetVdoEmbedEnabled(bool enabled) => Update(s => s with { IsVdoEnabled = enabled });

    public void AdjustScore(PlayerSide side, int delta) => UpdateFeaturedMatch(m =>
    {
        var leftWins = side == PlayerSide.Left ? Math.Clamp(m.LeftPlayer.SeriesWins + delta, 0, 4) : m.LeftPlayer.SeriesWins;
        var rightWins = side == PlayerSide.Right ? Math.Clamp(m.RightPlayer.SeriesWins + delta, 0, 4) : m.RightPlayer.SeriesWins;

        var isGf = m.Format == StarCupMatchFormat.GrandFinalCrownBo5Bo7;
        var isG7 = isGf && leftWins == 3 && rightWins == 3;
        var crown = m.CrownHolder;
        if (isGf && crown is not null)
        {
            if (crown == PlayerSide.Left && rightWins == 3)
            {
                crown = PlayerSide.Right;
            }
            else if (crown == PlayerSide.Right && leftWins == 3)
            {
                crown = PlayerSide.Left;
            }
        }

        PlayerSide? checkmate = null;
        if (isGf && !isG7 && crown is not null)
        {
            if (crown == PlayerSide.Left && leftWins >= 2)
            {
                checkmate = PlayerSide.Left;
            }
            else if (crown == PlayerSide.Right && rightWins >= 2)
            {
                checkmate = PlayerSide.Right;
            }
        }

        var nextGame = Math.Clamp(leftWins + rightWins + 1, 1, isGf ? 7 : 3);
        return m with
        {
            LeftPlayer = m.LeftPlayer with { SeriesWins = leftWins },
            RightPlayer = m.RightPlayer with { SeriesWins = rightWins },
            GameNumber = nextGame,
            CrownHolder = crown,
            CheckmateFor = checkmate,
            IsSuddenDeathGame7 = isG7
        };
    });

    public void SetCrownHolder(PlayerSide? holder) => UpdateFeaturedMatch(m =>
    {
        if (m.Format != StarCupMatchFormat.GrandFinalCrownBo5Bo7)
        {
            return m;
        }

        var isG7 = m.LeftPlayer.SeriesWins == 3 && m.RightPlayer.SeriesWins == 3;
        PlayerSide? checkmate = null;
        if (!isG7 && holder is not null)
        {
            if (holder == PlayerSide.Left && m.LeftPlayer.SeriesWins >= 2)
            {
                checkmate = PlayerSide.Left;
            }
            else if (holder == PlayerSide.Right && m.RightPlayer.SeriesWins >= 2)
            {
                checkmate = PlayerSide.Right;
            }
        }

        return m with { CrownHolder = holder, CheckmateFor = checkmate, IsSuddenDeathGame7 = isG7 };
    });

    public void AdjustArmageddonRound(int delta) => UpdateFeaturedMatch(m =>
    {
        if (m.Armageddon is null)
        {
            return m;
        }

        var next = Math.Clamp(m.Armageddon.CurrentRound + delta, 1, 30);
        return m with { Armageddon = m.Armageddon with { CurrentRound = next } };
    });

    public void ResetArmageddonRound() => UpdateFeaturedMatch(m =>
        m.Armageddon is null ? m : m with { Armageddon = m.Armageddon with { CurrentRound = 1 } });

    public void SetArmageddonBidLimit(int limit) => UpdateFeaturedMatch(m =>
        m.Armageddon is null ? m : m with { Armageddon = m.Armageddon with { BidRoundLimit = Math.Clamp(limit, 1, 15) } });

    public void ToggleDeck3Reveal() => UpdateFeaturedMatch(m =>
    {
        if (m.Armageddon is null)
        {
            return m;
        }

        var revealed = !m.Armageddon.IsDeck3Revealed;
        StarCupPlayerView UpdatePlayerDecks(StarCupPlayerView p) => p with
        {
            Decks = p.Decks.Select(d => d.IsOptionalDeck3
                ? d with
                {
                    IsHiddenUntilReveal = !revealed,
                    Status = revealed ? DeckSlotStatus.Active : DeckSlotStatus.Hidden
                }
                : d).ToList()
        };

        return m with
        {
            Armageddon = m.Armageddon with { IsDeck3Revealed = revealed },
            LeftPlayer = UpdatePlayerDecks(m.LeftPlayer),
            RightPlayer = UpdatePlayerDecks(m.RightPlayer)
        };
    });

    public void UpdateBranding(Func<StarCupBrandingConfig, StarCupBrandingConfig> transform) =>
        Update(s => s with { Branding = transform(s.Branding) });

    public void UpdateCasterNotes(string notes) => UpdateFeaturedMatch(m => m with { CasterNotes = notes });

    public void ToggleOverdue() => UpdateFeaturedMatch(m => m with { IsOverdue = !m.IsOverdue });

    public void ResetMockData() => Update(_ => StarCupMockData.CreateInitialSnapshot());

    private void UpdateFeaturedMatch(Func<StarCupMatchView, StarCupMatchView> transform) => Update(s =>
    {
        var updated = s.Matches
            .Select(m => m.Id == s.FeaturedMatchId ? transform(m) : m)
            .ToList();
        return s with { Matches = updated };
    });

    private void Update(Func<StarCupBroadcastSnapshot, StarCupBroadcastSnapshot> transform)
    {
        lock (_gate)
        {
            _snapshot = transform(_snapshot);
        }

        OnChange?.Invoke();
    }
}
