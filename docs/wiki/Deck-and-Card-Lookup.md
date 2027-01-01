> 🌐 **English** | [Tiếng Việt](Deck-and-Card-Lookup-vi)

# Deck & Card Lookup

This page covers how to render deck sharing codes into images, scan in-game exported deck screenshots back into sharing codes, look up Genius Invokation TCG action cards, and use automatic deck-code and deck-image recognition in configured server channels.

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

## 2. Scan an Exported Deck Image (`/deck-scan` & Context Menu)

Converts an in-game exported Genius Invokation TCG deck image (*Casket of Tomes → Preview Deck → Share → Save*) into 3 character cards, 30 action cards, a 68-character sharing code, and a rendered preview image. Works across all game languages (EN, VI, JP, CN, KR) as well as standard, gold Dynamic Skin, and blue Arcane Legend borders.

### Slash Command Syntax

```text
/deck-scan image:<attachment> [type:<style>] [validation_rule:<rule>] [lang:<locale>]
```

### Parameters

| Parameter | Required | Default | Description |
| :--- | :--- | :--- | :--- |
| `image` | Yes | — | In-game exported deck image (`PNG`, `JPEG`, or `WebP`, max **10 MB**, max `4096×4096` / `16 MP`). Resized or compressed exports preserving the `1200:1630` aspect ratio are supported. |
| `type` | No | `img-game-background` | Output image style (`img-game-background`, `img-simplest`, or `img-genshincards`). |
| `validation_rule` | No | `Playable` | `Playable` or `Decodable`. |
| `lang` | No | `en-us` | Language for rendered card names (15 supported HoYoLAB locales via autocomplete). |

### Message Context Menu (`Scan Deck Image`)

Right-click (or long-press on mobile) any message containing exported deck image attachments (including forwarded messages) and choose **Apps → Scan Deck Image**:
- Works in **Servers**, **Bot DMs**, and **DMs**.
- Always replies **ephemerally** (visible only to you).
- Scans up to **4 supported image attachments** per message.

### Low-Confidence Slot Warnings

If any card slot scores below the confidence threshold or closely matches another card, the bot highlights the reply in orange and lists the 1-based slot number(s) and top candidate card IDs so you can verify before locking a tournament deck or sharing the code.

---

## 3. Look Up an Action Card (`/tcg-card`)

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

## 4. Automatic Deck Code & Image Detection in Channels

If a server administrator has registered a channel for card code recognition (`/server cardcode add` — see [Server Administration](Server-Administration)), you do not even need to run `/deck` or `/deck-scan`:

1. Paste or forward a message containing one or more 68-character sharing codes **or** exported deck image attachment(s) into that channel (or a thread inside it).
   - **Text codes take precedence**: If a message contains both a valid 68-character sharing code and image attachments, only the text sharing code(s) are decoded to avoid duplicate replies.
   - Messages with **more than 4 image attachments** and no text sharing code are ignored silently.
2. The bot reacts with `🔍` while decoding/scanning:
   - **No valid deck codes or exported deck images found** (or attachment exceeds 10 MB / unsupported format / wrong aspect ratio): reacts with `❌`.
   - **1 valid deck found**: replies directly to your message with the rendered deck image, **Copy sharing code** button, and any low-confidence warnings, then replaces `🔍` with `✅`.
   - **Multiple valid decks found** *(up to 20 text codes, or up to 4 scanned images)*: posts a summary reply and creates a thread (`Sharing code list #...` or `Scanned deck list #...`) containing each deck image (or posts directly inside the current thread if you posted in a thread), then replaces `🔍` with `✅`.

---

## Related Pages

- [HoYoLAB Account Management](HoYoLAB-Account-Management) — Link an account to use `account-decks`
- [Card Stats & Daily Reports](Card-Stats-and-Reports) — Analyze card win rates and match counts
- [Server Administration](Server-Administration) — Configure auto deck-code channels (`/server cardcode`)
