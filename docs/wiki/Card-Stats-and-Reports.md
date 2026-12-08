> 🌐 **English** | [Tiếng Việt](Card-Stats-and-Reports-vi)

# Card Stats & Daily Reports

Analyze your character and action card performance over specific game versions or custom snapshot ranges, capture daily progress automatically, and subscribe to scheduled reports.

> **Prerequisite:** All commands on this page require an active linked HoYoLAB account. See [HoYoLAB Account Management](HoYoLAB-Account-Management).

---

## 1. Analyze Card Statistics (`/card`)

Computes total games, overall win rate, best/lowest win-rate characters, and most-used character & action cards for your active HoYoLAB account.

### Syntax

```text
/card [version:<ver>] [from:<milestone>] [to:<milestone>] [min_use_count:<threshold>] [top_win_rate_count:<n>] [top_use_count:<n>] [format:<img-dashboard | img-charts | embed>]
```

### Parameters

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `version` | No | *(none)* | Stats for a single game version (e.g. `4.7`, autocomplete). Compares that version's snapshot to the next version snapshot (or `Present` if it is the latest). |
| `from` | No | *(none)* | Starting snapshot milestone (game version, custom snapshot, or daily snapshot via autocomplete). Ignored if `version` is specified. |
| `to` | No | `Present` | Ending snapshot milestone. Defaults to live stats (`Present`; also accepts `current`, `live`, `present`). |
| `min_use_count` | No | `1%` | Minimum usage threshold for win-rate rankings (`Best win rate` / `Lowest win rate`). Accepts a percentage (e.g. `1%`, `5%`) or an integer game count (e.g. `10`). |
| `top_win_rate_count` | No | `5` | Number of characters shown in **Best win rate** and **Lowest win rate** (clamped to `1–15` in image formats). |
| `top_use_count` | No | `10` | Number of cards shown in **Top use count characters** and **Top use count actions** (clamped to `1–20` in image formats). |
| `format` | No | `img-dashboard` | Output style: `img-dashboard` (PNG summary with overall win-rate donut, card icons, and horizontal bar charts), `img-charts` (PNG analytics with Meta Matrix scatter plot and snapshot trend line), or `embed` (classic 3-embed text summary). |

- If `version`, `from`, and `to` are all omitted, `/card` reports your **All-time** statistics.

---

## 2. Manage Card Snapshots (`/card-snapshot`)

Snapshots store a point-in-time record of your total games, wins, and per-card usage/proficiency so you can measure deltas across days, patches, or tournaments.

### Save a Custom Milestone (`/card-snapshot save`)

```text
/card-snapshot save name:<milestone_name>
```

- `name` must be **1 to 50 characters** (e.g. `pre-tournament`, `season-start`).
- Captures your current HoYoLAB card statistics immediately under the `[Custom]` tag.

### List Saved Snapshots (`/card-snapshot list`)

```text
/card-snapshot list
```

- Displays an ephemeral list of up to 25 `[Version]` and `[Custom]` snapshots with timestamps, total games, and total wins.
- The embed footer shows the total count including how many `[Daily]` snapshots exist.

### Enable or Disable Daily Snapshots (`/card-snapshot daily`)

```text
/card-snapshot daily enabled:<True | False> [account:<UID>]
```

- When enabled, the bot automatically captures a daily snapshot for that linked account every day at **04:00 AM (game server reset time)**, even if it is not currently your active account.
- Use the optional `account` parameter (with UID autocomplete) to configure any linked account without switching your active account; if omitted, your active account is used.
- Daily snapshots (`Daily` and `Game Version`) belong to the in-game UID (`GameUid`), while `[Custom]` snapshots remain private to your Discord profile on that UID.
- Daily snapshots must be **enabled** before subscribing to daily reports.

### Delete a Custom Snapshot (`/card-snapshot delete`)

```text
/card-snapshot delete name:<milestone_name>
```

- Deletes a `[Custom]` snapshot (supports autocomplete).
- System snapshots (`[Daily]` and `[Game Version]`) cannot be deleted.

---

## 3. Subscribe to Daily Reports (`/card-snapshot report`)

Receives an automated summary of matches played, character win rates, and top cards whenever your daily stats change at **04:00 AM server reset**.

> **Required First Step:** Enable daily snapshots on the target HoYoLAB account first with `/card-snapshot daily enabled:True`.

### Where Daily Reports Can Be Delivered

1. **Direct Messages (DMs) — Private:**
   - Run `/card-snapshot report subscribe` inside a DM with the bot.
   - Make sure **"Allow direct messages from server members"** is turned on in your Discord Privacy Settings so the bot can message you.
2. **Server Threads — Shared / Community:**
   - Run `/card-snapshot report subscribe` inside a **Discord Thread** whose parent channel has been approved by a server administrator (`/server report-channel add` — see [Server Administration](Server-Administration)).
   - Only the thread creator/owner or an existing subscriber in that thread can subscribe or unsubscribe accounts there.
   - *(Running this command in a normal server channel outside a thread will not subscribe; move into an approved thread or use DMs.)*

### Commands

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/card-snapshot report subscribe` | `[account:<UID>]` *(defaults to active account)* | Subscribes the account to daily reports in the current Thread or your DMs. |
| `/card-snapshot report unsubscribe` | `[account:<UID>]` *(defaults to active account)* | Unsubscribes the account from daily reports in the current Thread or your DMs. |
| `/card-snapshot report list` | — | In a Thread: lists accounts subscribed to that thread. In DMs: lists all your DM and Server Thread subscriptions. Also displays **Suggested Report Servers** (with invite links when available) if you want a community server to host thread reports. |

---

## Related Pages

- [HoYoLAB Account Management](HoYoLAB-Account-Management) — Link or switch your active HoYoLAB account
- [TCG Match Tracking](TCG-Match-Tracking) — Real-time per-match alerts and `/tcg-track stats|history`
- [Server Administration](Server-Administration) — Approve report parent channels (`/server report-channel`)
- [Getting Started](Getting-Started) — Overview of server vs. DM command support
