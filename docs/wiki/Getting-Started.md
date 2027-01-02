> 🌐 **English** | [Tiếng Việt](Getting-Started-vi)

# Getting Started

This guide helps you start using **Fischl TCG Bot** (`gitcg-netcord`) in Discord servers or Direct Messages (DMs).

> **Note on Bot UI Language:** The Discord bot supports both **English (`en-US`, default)** and **Vietnamese (`vi-VN`)**. It automatically follows your personal preference (set in `/dashboard`), your server's default (`/server language set`), or your Discord client locale. Card and deck lookups also default to the resolved language (`vi-vn` / `en-us`) when `lang` is omitted.

---

## 1. Where You Can Use the Bot

All player commands work in **both Discord servers and Direct Messages (DMs)** with the bot:

| Context | Supported Commands | Notes |
| :--- | :--- | :--- |
| **Discord Server Channels** | `/dashboard`, `/ping`, `/deck`, `/tcg-card`, `/tcg`, `/card`, `/hoyolab *`, `/card-snapshot save\|list\|daily\|delete`, `/tcg-track enable\|disable\|subscribe\|unsubscribe\|destinations\|stats\|history` | Auto deck-code detection and direct `/tcg-track subscribe` require channels configured by server admins (`/server *` requires `ManageGuild`) |
| **Server Threads** | All commands above + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Thread reports and match notifications require the parent channel to be approved by a server admin |
| **Direct Messages (DMs)** | All player commands + `/card-snapshot report subscribe\|unsubscribe\|list`, `/tcg-track subscribe\|unsubscribe` | Make sure **"Allow direct messages from server members"** is enabled in Discord Privacy Settings to receive DM reports and match alerts |

---

## 2. Start with `/dashboard` (Recommended)

Run `/dashboard` anywhere (server channel, thread, or DM) to open an **ephemeral interactive hub** showing your complete bot status and quick actions in one place:

- **Overview**: Active HoYoLAB UID, daily snapshot & report status, match-tracking status, and one-click triggers for Card Stats, Match Stats, and Recent Replays.
- **Accounts**: Switch your active UID from a dropdown, link a new account, update credentials, or remove an account.
- **Snapshots & Reports**: Toggle daily 04:00 AM capture, save or delete custom milestones, and configure DM or server-thread report delivery.
- **Match Tracking**: Toggle match polling, subscribe/unsubscribe destinations, and inspect tracked match stats or recent history.
- **Lookup & Play**: Quick deck-code decoder modal and clickable command shortcuts for `/deck`, `/tcg-card`, `/duel`, and `/tcg`.

> Results opened from `/dashboard` (`Card Stats`, `Match Stats`, `Match History`, `Recent Replays`, `Quick Decode Deck`) appear as private follow-up messages with an optional **Share to Channel** button when inside a server.

---

## 3. Quick Health Check (`/ping`)

Use `/ping` anytime to verify that the bot is online and responding. It replies with `Pong!`.

---

## 4. Commands You Can Use Immediately vs. Account Required

### Ready to Use (No HoYoLAB Account Needed)

| Command | Purpose | Details |
| :--- | :--- | :--- |
| `/dashboard` | Open your unified player status & feature navigation hub | — |
| `/deck` | Render a deck image from a sharing code | [Deck & Card Lookup](Deck-and-Card-Lookup) |
| `/tcg-card` | Look up an action card's cost and effect | [Deck & Card Lookup](Deck-and-Card-Lookup) |
| `/tcg uid:<UID>` | View recent Genius Invokation TCG match replays for a public UID | [HoYoLAB Account Management](HoYoLAB-Account-Management) |
| `/ping` | Check if the bot is responsive | — |

### Requires a Linked HoYoLAB Account (`/hoyolab add`)

Linking a HoYoLAB account unlocks personal features and private statistics:

| Command | Purpose | Details |
| :--- | :--- | :--- |
| `/hoyolab list\|add\|switch\|remove` | Manage one or more linked Genshin Impact / HoYoLAB accounts | [HoYoLAB Account Management](HoYoLAB-Account-Management) |
| `/deck sharing_code:account-decks` | Pick and render decks saved in your active HoYoLAB account | [Deck & Card Lookup](Deck-and-Card-Lookup) |
| `/tcg` *(without `uid`)* | Automatically look up replays for your active account | [HoYoLAB Account Management](HoYoLAB-Account-Management) |
| `/card` | Analyze character & action card win rates and usage over versions or snapshots | [Card Stats & Daily Reports](Card-Stats-and-Reports) |
| `/card-snapshot ...` | Save milestone snapshots, toggle 04:00 AM daily capture, and subscribe to daily reports | [Card Stats & Daily Reports](Card-Stats-and-Reports) |
| `/tcg-track ...` | Enable 5-minute match polling, receive new match alerts, and query tracked stats & history | [TCG Match Tracking](TCG-Match-Tracking) |

---

## Next Steps

- Want to render deck codes right away? Read [Deck & Card Lookup](Deck-and-Card-Lookup).
- Ready to track your card win rates and daily match deltas? Link your account in [HoYoLAB Account Management](HoYoLAB-Account-Management).
- Want automatic notifications after each new TCG match? See [TCG Match Tracking](TCG-Match-Tracking).
- Managing a Discord server? Check [Server Administration](Server-Administration).
