> 🌐 **English** | [Tiếng Việt](TCG-Match-Tracking-vi)

# TCG Match Tracking

Automatically monitor your HoYoLAB Genius Invokation TCG match list, receive real-time Discord notifications for newly completed matches, filter competitive game modes, exclude individual matches from statistics, and query your tracked match history and win rates.

> **Prerequisite:** All `/tcg-track` commands require a linked HoYoLAB account (`/hoyolab add`). See [HoYoLAB Account Management](HoYoLAB-Account-Management).
>
> **How this differs from `/card-snapshot`:** `/card` and `/card-snapshot` measure aggregate card usage/proficiency deltas at **04:00 AM server reset**, whereas `/tcg-track` polls your recent match list every **5 minutes** *(default)* and records individual match results, lineups, and modes.

---

## 1. Enable or Disable Match Tracking (`/tcg-track enable`, `/tcg-track disable`)

### Enable Tracking (`/tcg-track enable`)

```text
/tcg-track enable [account:<UID>]
```

- `account` *(optional)*: Linked HoYoLAB UID (autocomplete). Defaults to your active account.
- **Silent baseline seeding:** On activation, the bot fetches your current recent matches and stores them silently as a baseline so older matches do not trigger spam notifications.
- **Automatic DM fallback:** If the account does not yet have any active notification destinations, the bot automatically subscribes your **Direct Messages**. If Discord DMs are blocked, it prompts you to enable **"Allow direct messages from server members"** or subscribe to an approved server channel or thread.

### Disable Tracking (`/tcg-track disable`)

```text
/tcg-track disable [account:<UID>]
```

- Stops periodic polling for that HoYoLAB UID.
- **Previously tracked match records are preserved**, so `/tcg-track stats` and `/tcg-track history` continue to work.

---

## 2. Manage Notification Destinations (`/tcg-track subscribe`, `/tcg-track unsubscribe`, `/tcg-track destinations`)

Match notifications can be delivered to **Direct Messages (DMs)**, **approved direct server channels**, and/or **approved Discord Server Threads**.

> **Required First Step:** Run `/tcg-track enable` on the target HoYoLAB account before subscribing destinations.

| Subcommand | Parameters | Where to Run | Notes |
| :--- | :--- | :--- | :--- |
| `/tcg-track subscribe` | `[account:<UID>]` `[channel:<#channel\|#thread>]` | DM, approved Server Channel, or approved Server Thread | Subscribes the current DM, or the targeted server channel/thread (defaults to the current channel) to match notifications. Direct server channels must be approved via `/server match-channel add` (allowing you to subscribe from another channel in the same server if chat is restricted in the feed channel). For server threads, the parent channel must be approved via `/server report-channel add`, and only the **thread owner** or an **existing subscriber** in that thread (including an active daily-report subscriber in a bot-created daily report thread) can manage subscriptions. |
| `/tcg-track unsubscribe` | `[account:<UID>]` `[channel:<#channel\|#thread>]` | DM, Server Channel, or Server Thread | Removes notifications for your UID from the current DM or the targeted server channel/thread (for threads, the same thread permission rules apply). |
| `/tcg-track destinations` | — | Server, Thread, or DM | Ephemeral summary listing all your active Direct Message, Server Channel, and Server Thread match notification destinations. |

> **Automatic Cleanup:** If a DM, channel, or thread becomes inaccessible (`Forbidden` or `NotFound`), if an admin removes an approved direct channel via `/server match-channel remove`, or if you remove the HoYoLAB account via `/hoyolab remove`, the bot automatically disables affected destinations while preserving past `TrackedMatches` history. Because tracked matches are stored by in-game UID rather than your Discord user ID, re-linking the same UID (even on a different Discord account) keeps all previously recorded match history and stats intact.

---

## 3. Match Mode Whitelist & Interactive Exclusion Buttons

Not every TCG mode belongs in competitive win-rate statistics (for example, casual `Duel` matches vs. matchmaking). Each newly detected match is evaluated against the bot's configured `MatchType` whitelist:

- **Whitelisted modes (default):**
  - `Matching Mode`
  - `Arena of Champions`
  - `Teammate Invitation`
- **Behavior for whitelisted modes:**
  - Delivers a rendered **Match Card** image (`Victory` / `Defeat`, match mode, player names, character portraits and names for both lineups) paired with a compact embed showing your **Current Streak**, **Today's W-L** (resetting at `04:00 AM` server time), statistics status, server timestamp, and UID (falling back to a structured text embed if image rendering fails).
  - Counts toward `/tcg-track stats` by default (`Included in tracked statistics`).
  - Random matchmaking modes (`Matching Mode`, `Arena of Champions`) are always counted in statistics and do not display an exclusion button.
  - Toggleable teammate matches (`Teammate Invitation` by default) include an interactive **Exclude from Stats** button underneath the notification so any Discord user currently linked to that UID can exclude an unwanted casual match at any time, turning the button into **Restore to Stats** to re-include it later and refreshing Today's W-L and Current Streak in place.
- **Behavior for non-whitelisted modes:**
  - Still delivers the match notification (`Excluded from statistics (mode not tracked)`) so you see every new match, without counting it toward `/tcg-track stats` (and without a toggle button).

---

## 4. Query Tracked Statistics & History (`/tcg-track stats`, `/tcg-track history`)

### Win-Rate, Lineup & Matchup Statistics (`/tcg-track stats`)

```text
/tcg-track stats [match_type:<mode>] [days:<n>] [character:<name>] [min_games:<n|p%>] [account:<UID>]
```

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `match_type` | No | *(all whitelisted)* | Filter statistics to a specific match mode with autocomplete (e.g. `Matching Mode`, `Arena of Champions`). |
| `days` | No | *(all time)* | Include only matches from the last `N` days (must be greater than `0`). |
| `character` | No | *(all)* | Filter statistics to matches where your lineup included this character (autocomplete). |
| `min_games` | No | `3` | Minimum games required for Best/Lowest win-rate rankings (`3` or percentage like `10%`). |
| `account` | No | Active account | Linked HoYoLAB UID via autocomplete. |

Responds with an **interactive single-message report** (controlled by the command invoker via **Overview**, **Lineups**, **Characters**, and **Matchups** tabs plus **7d**, **30d**, and **All** quick timeframe buttons), computed strictly from matches included in statistics:
1. **Overview (with visual dashboard image):** Total games, W/L record, overall win rate donut gauge, current/best/worst streaks, recent form timeline (up to 10 matches), per-mode breakdown (when `match_type` is not filtered), and top lineups.
2. **Lineups:** Most played canonicalized 3-character lineups plus thresholded Best/Lowest win-rate lineups with character names and icons.
3. **Characters:** Top 10 most used characters plus thresholded Best/Lowest win-rate characters.
4. **Matchups:** Most-faced and hardest opponent characters, most-faced opponent lineups with your win rate against them, and frequent head-to-head opponents (2+ matches).

### Recent Match History (`/tcg-track history`)

```text
/tcg-track history [limit:<1-25>] [match_type:<mode>] [included_only:<True | False>] [account:<UID>]
```

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `limit` | No | `10` | Number of recent matches to display (clamped between `1` and `25`). |
| `match_type` | No | *(all)* | Filter by match mode (e.g. `Matching Mode`, `Duel`). |
| `included_only` | No | `False` | When `True`, shows only matches included in statistics. |
| `account` | No | Active account | Linked HoYoLAB UID via autocomplete. |

Each row displays the match mode, inclusion badge (`[Included]`, `[Skipped]`, or `[Excluded Mode]`), outcome, opponent name, your character lineup emojis, and server timestamp.

---

## Related Pages

- [HoYoLAB Account Management](HoYoLAB-Account-Management) — Link, switch, or safely remove HoYoLAB accounts
- [Card Stats & Daily Reports](Card-Stats-and-Reports) — Aggregate card usage/win-rate stats via `/card` and `/card-snapshot`
- [Server Administration](Server-Administration) — How admins approve direct match channels (`/server match-channel add`) and report parent channels (`/server report-channel add`)
