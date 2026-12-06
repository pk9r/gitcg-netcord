> 🌐 **English** | [Tiếng Việt](HoYoLAB-Account-Management-vi)

# HoYoLAB Account Management

Link one or more HoYoLAB / Genshin Impact accounts to unlock `/tcg` (without typing a UID), `/deck sharing_code:account-decks`, `/card`, `/card-snapshot`, and `/tcg-track`.

---

## 1. Link a HoYoLAB Account (`/hoyolab add`)

Run `/hoyolab add` (or click **Add account** in `/hoyolab list`) to open an interactive modal dialog requesting:

1. **`Hoyolab user ID (ltuid_v2)`** *(up to 10 characters)*
2. **`Hoyolab token (ltoken_v2)`** *(starts with `v2_...`, up to 255 characters)*

### How to Find `ltuid_v2` and `ltoken_v2`

1. Open [HoYoLAB](https://www.hoyolab.com/) in a desktop browser and log in to your account.
2. Open Developer Tools (`F12` or `Ctrl+Shift+I` / `Cmd+Option+I`).
3. Go to **Application** *(Chrome/Edge)* or **Storage** *(Firefox)* → **Cookies** → `https://www.hoyolab.com`.
4. Copy the values of **`ltuid_v2`** and **`ltoken_v2`** and paste them into the Discord modal.

> **Security & Privacy:** Never paste `ltoken_v2` in a public Discord channel. Discord modals submit privately to the bot and responses to `/hoyolab` commands are ephemeral (visible only to you).

If your HoYoLAB account has multiple Genshin Impact game records across regions, the bot displays a dropdown menu so you can pick the specific UID/region to link.

---

## 2. View & Switch Accounts (`/hoyolab list`, `/hoyolab switch`)

### `/hoyolab list`

Displays an ephemeral embed listing all linked Genshin Impact accounts (`Nickname [Active]`, Adventure Rank level, server region, and UID) along with three action buttons:
- **Add account** — Opens the linking modal.
- **Update active account** — Switches which linked UID is used by default.
- **Remove account** — Starts the removal confirmation flow.

### `/hoyolab switch`

```text
/hoyolab switch account:<UID>
```

Sets the specified linked Genshin Impact UID as your active account (supports autocomplete). Your active account is used by default for `/tcg`, `/card`, `/card-snapshot *`, `/tcg-track *`, and `/deck sharing_code:account-decks`.

---

## 3. Remove an Account Safely (`/hoyolab remove`)

```text
/hoyolab remove account:<UID>
```

You can also click **Remove account** inside `/hoyolab list`.

- The bot displays a confirmation prompt with **Confirm Remove** and **Cancel** buttons.
- Removing an account unlinks it from your Discord profile, stops automated daily snapshot captures and daily report deliveries, and disables periodic match tracking (`/tcg-track`) along with its active notification destinations for that account.
- **Historical snapshots and tracked match records are preserved** (soft delete), so past card and match statistics are not lost.
- If you remove your active account while other linked accounts remain, you can select a fallback active account.

---

## 4. Check Recent Match Replays (`/tcg`)

Displays recent Genius Invokation TCG match replays (`Victory` / `Defeat`, match mode, both players' character lineups, and match timestamps).

```text
/tcg [uid:<UID>] [server:<region>]
```

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `uid` | No | Active account UID | Genshin Impact UID. Required if you have not linked a HoYoLAB account. |
| `server` | No | Auto-detected | Server region (`Asia Server`, `Europe Server`, `America Server`, or `Auto`). |

### UID Server Auto-Detection

When `server` is omitted and you provide a UID directly, the bot detects the region automatically:
- Starts with `6` *(9 digits)* or second digit is `6` *(10 digits)* → **America** (`os_usa`)
- Starts with `7` *(9 digits)* or second digit is `7` *(10 digits)* → **Europe** (`os_euro`)
- Starts with `8` *(9 digits)* or second digit is `8` *(10 digits)* → **Asia** (`os_asia`)

> **Tip:** If a player's Battle Chronicles privacy settings are restricted on HoYoLAB, looking up their UID without linking an account may fail. Linking your own account via `/hoyolab add` lets you view your own records anytime.

---

## Related Pages

- [Card Stats & Daily Reports](Card-Stats-and-Reports) — Use your linked account with `/card` and `/card-snapshot`
- [TCG Match Tracking](TCG-Match-Tracking) — Automatically track new matches and view `/tcg-track stats|history`
- [Deck & Card Lookup](Deck-and-Card-Lookup) — Render saved in-game decks with `/deck sharing_code:account-decks`
