# Wild league card definitions

> **Card data: not ours.** As in the parent folder ([facts/README.md](../README.md), NOTICE section 5), card names,
> card text and card numbers here belong to Blizzard Entertainment. They come from HearthstoneJSON's `v1/latest`
> card tables, not from a game client.

The engine's shipped card file (`facts/violet-hold-2026-09.json`) is frozen. It has no cards from 2020–2024, and
some of its older cards are at old numbers. The Wild league work adds generated files next to it, in this subfolder
so that nothing which lists `facts/<meta>*.json` (the locale loaders, the plugin's resources, the launcher staging)
ever sees them:

| File | Holds | Read by |
|---|---|---|
| `wild.json` | 916 cards the shipped file does not have | `engine/SabberStoneCore/src/Loader/LeagueFacts.cs` |
| `wild-patch.json` | 49 cards whose printed values or text differ in the shipped file | the same |
| `source/cards.zh.json`, `source/cards.en.json` | the slimmed card tables both files were generated from (Chinese: values; English: names and text) | the Python tools only |

Schema version 1, the row format of the shipped file's overlay rows, `meta` = `league-wild`. `overlay.sourceBuild`
names the source and `overlay.exportSha256` is the SHA-256 of the Chinese table.

Status (2026-12-20): the engine loads both files (`LeagueFacts`, called from `CardLoader.Load`). All opponent-pool
cards have behaviour; league behaviours live in single-card files under
`engine/SabberStoneCore/src/CardSets/Client/Sets/League/<ID>.cs` and register by `[LeagueCard]` (936 attributes, 28 of
them base-file rows without `Version`). The 49 corrections only apply to games started with `GameConfig.WildLeague = true`;
the shipped definitions, goldens and locale checks stay as they are, and with the switch off every upstream card is
unchanged. See `docs/WILD_LEAGUE_TRACKER.md` section 2.1 for proofs and counts.

A Wild league match also draws every random and discover effect from the Wild league pool: the installed Standard
pool plus each implemented, collectible Wild card (`engine/SabberStoneCore/src/Loader/LeaguePools.cs`), with card
Standard/Wild membership derived from the set rotation config (`facts/league/sets.json`,
`Loader/StandardSets.cs`). See [docs/WILD_LEAGUE_TRACKER.md](../../docs/WILD_LEAGUE_TRACKER.md), milestone M1 and the
Wild pool section.

Regenerate (the committed tables reproduce the committed files byte for byte):

    python tools/gen_league_facts.py

Refresh the tables first when HearthstoneJSON has a newer `latest` (needs the network), then regenerate:

    python tools/league/carddb.py update
