> 🌐 **English** | [Tiếng Việt](Server-Administration-vi)

# Server Administration

Configure server-wide features of **Fischl TCG Bot** (`gitcg-netcord`), including auto deck-code channels, approved parent channels for daily report and match-tracking threads, and your server's public invite link.

> **Prerequisites & Permissions:**
> - All `/server` commands work **only inside a Discord server** (never in Direct Messages).
> - Requires the **Manage Server (`ManageGuild`)** or **Administrator** permission.
> - All `/server` responses are **ephemeral** (visible only to the administrator running the command).

---

## 1. View Configuration Dashboard (`/server overview show`)

```text
/server overview show
```

Displays a single ephemeral dashboard summarizing:
- Configured **Server Invite URL** (and last updated time)
- All registered **Card Code Channels** (with their image style)
- All approved **Daily Report Channels** (and registration date)
- Quick admin command reminders

---

## 2. Configure Public Server Invite (`/server invite`)

When players run `/card-snapshot report list` in Direct Messages, the bot can display **Suggested Report Servers**—community servers that have approved report channels and a configured invite URL—so players can join and subscribe inside a community thread.

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/server invite set` | `url:<https://discord.gg/...>` | Sets or updates the server's public invite link (must be a valid `http://` or `https://` URL). |
| `/server invite view` | — | Shows the currently configured invite URL and when it was last updated. |
| `/server invite remove` | — | Removes the configured invite URL from this server. |

---

## 3. Manage Auto Deck-Code Channels (`/server cardcode`)

Registers channels where the bot automatically detects 68-character Genshin Impact TCG sharing codes pasted or forwarded by members and replies with rendered deck images (no `/deck` command needed).

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/server cardcode add` | `[channel:<#channel>]` `[type:<style>]` | Registers (or updates) a channel for automatic deck-code decoding. `channel` defaults to the current channel; `type` defaults to `img-game-background`. |
| `/server cardcode remove` | `[channel:<#channel>]` | Unregisters a channel (defaults to the current channel). |
| `/server cardcode list` | — | Lists all registered card-code channels and their active decode styles in this server. |

### Supported Image Styles (`type`)

- **`img-game-background`** *(default)*: Full in-game background layout with character portraits and action cards.
- **`img-simplest`**: Minimal, compact grid layout for fast scanning.
- **`img-genshincards`**: Layout styled after genshincards with dice costs and card breakdown.

*(Note: Select one of the three image styles above when configuring `/server cardcode add`.)*

---

## 4. Manage Approved Thread Parent Channels (`/server report-channel`)

To keep public server channels tidy, players cannot subscribe `/card-snapshot report` or `/tcg-track` directly to arbitrary channels. Instead, server administrators approve one or more **parent channels**, and players subscribe inside **Discord Threads** created under those channels.

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/server report-channel add` | `[channel:<#channel>]` | Approves a parent channel for thread-based `/card-snapshot report` and `/tcg-track` subscriptions (defaults to the current channel). |
| `/server report-channel remove` | `[channel:<#channel>]` | Removes approval from a parent channel (defaults to the current channel). |
| `/server report-channel list` | — | Lists all approved report parent channels in this server. |

> **Tip:** Make sure the bot has permission to **View Channel**, **Send Messages in Threads**, and **Embed Links** inside your approved parent channels so scheduled reports and match notifications deliver reliably.

---

## Related Pages

- [Deck & Card Lookup](Deck-and-Card-Lookup) — How automatic deck-code recognition behaves for members
- [Card Stats & Daily Reports](Card-Stats-and-Reports) — How members subscribe threads with `/card-snapshot report subscribe`
- [TCG Match Tracking](TCG-Match-Tracking) — How members subscribe threads with `/tcg-track subscribe`
