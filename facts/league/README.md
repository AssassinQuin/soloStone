# Wild league card definitions

> **Card data: not ours.** As in the parent folder ([facts/README.md](../README.md), NOTICE section 5), card names,
> card text and card numbers here belong to Blizzard Entertainment. They come from HearthstoneJSON's `v1/latest`
> card tables, not from a game client.

The engine's shipped card file (`facts/violet-hold-2026-09.json`) is generated, never hand-edited: the base-file
refresh step (`python tools/gen_league_facts.py --refresh-base`) writes the card table's values into its rows
(2026-12-21, single data source — the engine holds one definition per card; the old `wild-patch.json` corrections
file is retired). It has no cards from 2020–2024; the Wild league work adds one generated file next to it, in this
subfolder so that nothing which lists `facts/<meta>*.json` (the locale loaders, the plugin's resources, the launcher
staging) ever sees it:

| File | Holds | Read by |
|---|---|---|
| `wild.json` | 1,011 cards the shipped file does not have | `engine/SabberStoneCore/src/Loader/LeagueFacts.cs` |
| `source/cards.zh.json`, `source/cards.en.json` | the slimmed card tables both files were generated from (Chinese: values; English: names and text) | the Python tools only |

Schema version 1, the row format of the shipped file's overlay rows, `meta` = `league-wild`. `overlay.sourceBuild`
names the source and `overlay.exportSha256` is the SHA-256 of the Chinese table. Generated and fully refreshed rows carry three digests.
`fp` identifies the complete tracked source revision. `statsFp` tracks printed cost, attack, health and armor.
`behaviorFp` covers the remaining tracked fields, including normalized bilingual text, spell damage and overload.
`Card.FactsVersion` and the registration's `Version` use only `behaviorFp`.

Status (2026-12-21): the engine loads the league file (`LeagueFacts`, called from `CardLoader.Load`), and the shipped
file's refreshed rows come in with it. All opponent-pool cards have behaviour; league behaviours live in single-card
files under `engine/SabberStoneCore/src/CardSets/Client/Sets/League/<ID>.cs` and register by `[LeagueCard]`. Every
game sees the same definition — there is no second version to switch on. See `docs/WILD_LEAGUE_TRACKER.md` section
2.1 for proofs and counts.

A Wild league match also draws every random and discover effect from the Wild league pool: the installed Standard
pool plus each implemented, collectible Wild card (`engine/SabberStoneCore/src/Loader/LeaguePools.cs`), with card
Standard/Wild membership derived from the set rotation config (`facts/league/sets.json`,
`Loader/StandardSets.cs`). See [docs/WILD_LEAGUE_TRACKER.md](../../docs/WILD_LEAGUE_TRACKER.md), milestone M1 and the
Wild pool section.

Regenerate (the committed tables reproduce the committed files byte for byte):

    python tools/gen_league_facts.py

Refresh the tables first when HearthstoneJSON has a newer `latest` (needs the network), then regenerate:

    python tools/league/carddb.py update

## Review a card

Start with `python -I -B tools/league/card_impact.py CS2_029 --check`. For a patch, replace the IDs with
`--since <snapshot-id>` from `db/index.json`. JSON lines include reverse references, proof groups and development
question IDs. The check sends audit findings to stderr. Static references miss dynamic calls and may include
unrelated proofs from the same file. Use `--dump <implemented.tsv>` to attach runtime implementation status.
A missing dump leaves that field unknown. Similar effects use trigger, operation, target, keywords and spell scaling.
They provide examples for review. Question matches measure neither training exposure nor transfer.

For new cards add `--spec-out private/audit/new.tsv` and, for a token or enchantment, `--aux ID=AUX_ID`.
Review the TSV and run `python -I -B tools/league/cardgen/generate.py --spec private/audit/new.tsv --out-root .`.
The generator validates the group before creating a separate card and proof file per ID. Unsupported effects stay
manual. Run each new `card-<ID>` proof and verify pool membership.

For an already reviewed base card use `python -I -B tools/gen_league_facts.py --refresh-stats ID ...`.
The whole group is rejected for changed English effect text, stale behavior fingerprints or identity conflicts.
Unversioned cards still require review of keywords and mechanics. Scoped snapshots stay private to their owners.

Run `python -I -B tools/league/carddb.py audit AT_011 AT_063 GDB_331` to compare specific IDs.
Omit IDs to scan all public definitions. Exit 1 indicates review candidates, including missing source records,
differences in dbfId, cost, attack, health or durability, English text, fingerprints, and multiple explicit sites.
An unpinned row has no historical fingerprint to compare. The scan does not certify behaviour or detect every tag change.

Both registration phases use `[LeagueCard]`. The audit labels early modules as `standard` and later ones as
`league`. The `+CardDef` suffix means the loader first applied an upstream definition for this ID.
A declaration with `StandardModule = true` keeps the early registration phase. `UsesLegacy = true` tracks
the upstream definition even when it came from an alias. The loader rejects a mismatch in either direction.
Follow the set rotation for format eligibility.

The filenames and line numbers are static hints relative to `engine/SabberStoneCore/src/CardSets`.
Follow the load order in `Loader/CardContainer.cs` before changing a card. A rebalanced print can reference its original,
and a later module can replace the original power while retaining its targeting rules. Dynamic registrations may have no hint.
Run the relevant card proof and `./solo test league-facts league-versions` after changes.

`tools/league/card_index.py` reads the public base rows, base overlay and generated Wild supplement.
It excludes scoped snapshots and preserves the two shared hero power numbers recognized by the engine.
The file split still matters to legacy random pools. Keep `wild.json` generated and never move a row to change pool membership.
`carddb.py stale` checks both phases of registration pins against embedded definitions.
`carddb.py update` and `diff` include unpinned public definitions when identifying project changes.

For a new card, use 0 and an empty fingerprint in the generator TSV to derive identity from its definition.
Explicit values must match. Inspect skipped registrations before attempting a migration.
`skeleton.py` leaves a new behaviour unimplemented until its author completes the effect and tests.


For a bulk migration, set `SOLOSTONE_DUMP_REGISTRATIONS` to an absolute path under the mounted
`private/audit/` directory and run the `league-versions` proof in the resident. The TSV records ID, dbfId,
registration phase, prior CardDef presence and definition fingerprint. Compare the before and after exports.
Run `LegacyConvert /src --unify-registrations <tsv> --dry-run` against the same source revision before writing.
The old set classes preserve dispatch order. Implementations live under `CardSets/Legacy/<ID>.cs` or alongside
their dependent attribute under `CardSets/Client/Sets/League/<ID>.cs`. Use `SOLOSTONE_DUMP_CARDDEFS` to compare
order, aliases, requirements, entourage and task types. Run `--split-attributes` before `--split-legacy`.
The one-time `--split-pins` conversion refuses stale pins and requires the original full digest.
