> 🌐 **English** | [Tiếng Việt](Server-Administration-vi)

# Server Administration

Configure server-wide features of **Fischl TCG Bot** (`gitcg-netcord`), including auto deck-code channels, approved parent channels for daily report and match-tracking threads, approved direct match-tracking channels, and your server's public invite link.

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
- All approved **Match Tracking Channels** (and registration date)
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

Registers channels where the bot automatically detects 68-character Genshin Impact TCG sharing codes **or** in-game exported deck images posted/forwarded by members and replies with rendered deck images (no `/deck` or `/deck-scan` command needed).

- **Text-code precedence**: When a message contains both valid 68-character text codes and image attachments, only the text codes are decoded.
- **Image auto-scan limits**: Accepts `PNG`, `JPEG`, and `WebP` attachments up to **10 MB** (up to **4 images** per message; messages with more than 4 images and no text codes are ignored silently).
- **Reactions**: Transitions `🔍` → `✅` on success, or `🔍` → `❌` when no valid deck code/image is found (including non-deck screenshots or unsupported attachments).
- **Required bot permissions**: **View Channel**, **Send Messages**, **Attach Files**, **Read Message History**, **Add Reactions**, and **Create Public Threads** (for multi-deck replies).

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

To keep public server channels tidy, daily report subscriptions (`/card-snapshot report`) and thread-based `/tcg-track` subscriptions require a **Discord Thread** created under an administrator-approved **parent channel**.

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/server report-channel add` | `[channel:<#channel>]` | Approves a parent channel for thread-based `/card-snapshot report` and `/tcg-track` subscriptions (defaults to the current channel). |
| `/server report-channel remove` | `[channel:<#channel>]` | Removes approval from a parent channel (defaults to the current channel). |
| `/server report-channel list` | — | Lists all approved report parent channels in this server. |

> **Tip:** Make sure the bot has permission to **View Channel**, **Send Messages in Threads**, and **Embed Links** inside your approved parent channels so scheduled reports and match notifications deliver reliably.

---

## 5. Manage Approved Direct Match-Tracking Channels (`/server match-channel`)

If you want members to receive `/tcg-track` match notifications directly inside a shared server channel (such as `#match-feed`) without creating threads, approve one or more standard text or announcement channels:

| Subcommand | Parameters | Description |
| :--- | :--- | :--- |
| `/server match-channel add` | `[channel:<#channel>]` | Approves a standard guild text or announcement channel for direct `/tcg-track subscribe` (defaults to the current channel; threads, forums, voice, and category channels are rejected). |
| `/server match-channel remove` | `[channel:<#channel>]` | Unregisters a direct match-tracking channel (defaults to the current channel) and automatically disables active match-tracking subscriptions targeting it. |
| `/server match-channel list` | — | Lists all approved direct match-tracking channels in this server. |

> **Tip:** Ensure the bot has **View Channel**, **Send Messages**, and **Embed Links** in approved match-tracking channels. Members can still subscribe from another channel using `/tcg-track subscribe channel:<#match-feed>` even if member messages are disabled in the feed channel.

---

## Related Pages

- [Deck & Card Lookup](Deck-and-Card-Lookup) — How automatic deck-code recognition behaves for members
- [Card Stats & Daily Reports](Card-Stats-and-Reports) — How members subscribe threads with `/card-snapshot report subscribe`
- [TCG Match Tracking](TCG-Match-Tracking) — How members subscribe approved channels or threads with `/tcg-track subscribe`

---

## Default Bot Language (`/server language`)

Server administrators (`ManageGuild` or `Administrator`) can configure the server's default bot UI language (`Auto`, `en-US`, or `vi-VN`):

- `/server language set locale:<auto|en-US|vi-VN>` — Set the server default language (users can still override individually via `/dashboard`).
- `/server language view` — View the currently configured default language.
- `/server language reset` — Reset the default language back to `Auto`.

Vietnamese command metadata uses hybrid ASCII names (e.g., `/server ngon-ngu dat`, `xem`, `dat-lai`).
