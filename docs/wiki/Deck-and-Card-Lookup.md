> 🌐 **English** | [Tiếng Việt](Deck-and-Card-Lookup-vi)

# Deck & Card Lookup

This page covers how to render deck sharing codes into images, look up Genius Invokation TCG action cards, and use automatic deck-code recognition in configured server channels.

---

## 1. Render a Deck Image (`/deck`)

Decodes a Genius Invokation TCG sharing code and renders an image showing the 3 character cards and 30 action cards.

### Syntax

```text
/deck sharing_code:<code | shortcut> [type:<style>] [validation_rule:<rule>] [lang:<locale>]
```

### Parameters

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `sharing_code` | Yes | — | A 68-character deck sharing code from Genshin Impact or HoYoLAB, **or** a special shortcut (`account-decks` / `hoyolab-accounts`). Supports autocomplete suggestions. |
| `type` | No | `img-game-background` | Visual layout for the rendered PNG image (see options below). |
| `validation_rule` | No | `Playable` | `Playable` (requires a complete legal deck) or `Decodable` (renders even if the deck is incomplete/draft). |
| `lang` | No | `en-us` | Card text/name language via autocomplete (15 supported HoYoLAB locales, including `en-us`, `vi-vn`, `zh-cn`, `ja-jp`, `ko-kr`, etc.). |

### Available Image Styles (`type`)

- **`img-game-background`** *(default)*: Full in-game style background with character portraits and action cards.
- **`img-simplest`**: Minimal, compact grid layout for fast scanning.
- **`img-genshincards`**: Layout styled after genshincards with dice cost and card breakdown.

### Shortcuts for Linked Accounts

- **`/deck sharing_code:account-decks`**: Fetches the deck list from your active HoYoLAB account and opens an ephemeral dropdown menu allowing you to select and render up to **5 decks** at once.
- **`/deck sharing_code:hoyolab-accounts`**: Opens your `/hoyolab list` account management panel directly.

### Interactive Copy Button

Every rendered deck message includes a **Copy sharing code** button underneath the image so you can grab the raw sharing code cleanly in an ephemeral reply (especially convenient on mobile).

---

## 2. Look Up an Action Card (`/tcg-card`)

Displays the dice cost, artwork, and formatted skill/effect description for any Genius Invokation TCG action card.

### Syntax

```text
/tcg-card card_id:<card> [lang:<locale>]
```

### Parameters

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `card_id` | Yes | — | Action card ID. Start typing the card name and select from Discord autocomplete. |
| `lang` | No | `en-us` | Language for card title and effect text (15 supported HoYoLAB locales via autocomplete, including `vi-vn`). |

---

## 3. Automatic Deck Code Detection in Channels

If a server administrator has registered a channel for card code recognition (`/server cardcode add` — see [Server Administration](Server-Administration)), you do not even need to run `/deck`:

1. Paste or forward a message containing one or more 68-character sharing codes into that channel (or a thread inside it).
2. The bot reacts with `🔍` while decoding:
   - **No valid deck codes found**: reacts with `❌`.
   - **1 valid deck code found**: replies directly to your message with the rendered deck image and **Copy sharing code** button, then replaces `🔍` with `✅`.
   - **Multiple valid deck codes found** *(up to 20 per message)*: posts a summary reply and creates a thread (`Sharing code list #...`) containing each decoded deck image (or posts directly inside the current thread if you posted in a thread), then replaces `🔍` with `✅`.

---

## Related Pages

- [HoYoLAB Account Management](HoYoLAB-Account-Management) — Link an account to use `account-decks`
- [Card Stats & Daily Reports](Card-Stats-and-Reports) — Analyze card win rates and match counts
- [Server Administration](Server-Administration) — Configure auto deck-code channels (`/server cardcode`)
