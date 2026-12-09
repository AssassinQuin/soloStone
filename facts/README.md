# Card data

> **Card data: not ours.** Card names, card text and card numbers in this folder belong to Blizzard Entertainment. They
> were taken from the Hearthstone game client and from the HearthstoneJSON card table. Nobody in this repository claims
> rights in them, and none of its licences (AGPL, CC BY) cover them. They are here only so the rules engine can show and
> play the cards. See [NOTICE](../NOTICE) section 5.

Two kinds of file:

- `violet-hold-2026-09.json` is the engine's base card file, one row per card. It came with upstream SoloStone and is never
  edited by hand: a card's stats and keywords come from it, its behaviour from the engine's card scripts.
- `league/` holds the Wild league files, generated from the HearthstoneJSON card table by `tools/gen_league_facts.py`:
  the cards the base file does not have, and the current numbers of the cards whose values changed. See
  [league/README.md](league/README.md).

## Schema of a card file, version 1

```text
{ "schemaVersion": 1, "meta": "<label>",
  "cards":   [ <row>, ... ],
  "overlay": { "schemaVersion": 1, "sourceBuild": "<client build>", "exportSha256": "<hex>", "cards": [ <row>, ... ] } }
```

| Row field | Required | Meaning |
|---|---|---|
| `id` | yes | Card ID |
| `dbf` | yes | Numeric card ID. Not unique: two pairs of base cards share one |
| `name` | overlay rows | English name. Absent means no name |
| `text` | overlay rows | Raw English text. Absent means no text, which is not the same as `""` |
| `textHash` | with `text` | First 16 hex digits of the SHA-256 of `text` as UTF-8. The loader does not read it |
| `tags` | yes | `[tag, value]` integer pairs in source order. A list, so a duplicate tag fails at load |
| `refs` | no | Referenced tags, same shape. The first value per tag wins |
| `reqs` | no | `[requirement, parameter]` pairs in order |
| `entourage` | no | Generated-card IDs in order |
| `originalId`, `originalDbf` | no | Overlay only: the card this one reprints |
| `snapshot` | no | Overlay only: a private token definition, never added to the card list |

`cards` and `overlay.cards` keep their source order: it sets the order of the card list, and so of random pools and the
first card per `dbf`. Overlay rows get the overlay rules in `CardLoader.Build`.

The base file carries no `reqs` or `entourage` rows; those come from the card scripts. The base file dropped what the
engine never reads: other locales, string tags other than name and text (artist, flavor, how-to-earn, targeting arrow
text), and the `version`, `name` and `cardID` attributes.
