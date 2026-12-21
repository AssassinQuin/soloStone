using System;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;

namespace SabberStoneCore.Presentation
{
    internal enum VisualPhase { Damage, DamageGroup, Heal, BoardBuff, Draw, Create, Summon, Armor }
    // Dying: the Deathrattle's own minion while its card is still on the board (in play, or in the graveyard because of this death),
    // else the owner's public hero. The default of every Deathrattle recipe: retail sources the cue at the dying minion.
    internal enum VisualSource { Hero, Effect, Inherit, Dying }
    internal enum VisualTargets { Resolved, None }

    // Pinned 37.0.0.254477. Admission/provenance: data/fx/subspell-recipes.tsv.
    // shortcut: these substitutes have packet tests, coordinator must accept native completion before rollout.
    // 配方行（卡 id → prefab 与播放参数）是常备策划数据，2026-12-21 迁到 facts/league/catalogs/sub-spell-recipes.json
    // （Loader.Catalogs 装载，重复键在装载处抛错）。行序＝文件序，查询按键元组进行，行序不影响播放；
    // 每行的录取理由（issue、隔离、直播核对）在该行的 note 字段，装载时忽略。
    internal sealed class SubSpellRecipe
    {
        internal readonly string Prefab;
        internal readonly VisualSource Source;
        internal readonly VisualTargets Targets;
        internal readonly bool Pulse, Group;
        internal SubSpellRecipe(string prefab, VisualSource source, VisualTargets targets, bool pulse = false, bool group = false)
        { Prefab = prefab; Source = source; Targets = targets; Pulse = pulse; Group = group; }
    }

    internal static class SubSpellRecipes
    {
        private static readonly Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe> Recipes = Load();

        private static Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe> Load()
        {
            if (!Loader.Catalogs.TryGet("sub-spell-recipes", out var element))
                throw new InvalidOperationException("catalogs: sub-spell-recipes is missing from facts/league/catalogs/.");
            static VisualPhase Phase(string name) => name switch
            {
                "damage" => VisualPhase.Damage, "damageGroup" => VisualPhase.DamageGroup, "heal" => VisualPhase.Heal,
                "boardBuff" => VisualPhase.BoardBuff, "draw" => VisualPhase.Draw, "create" => VisualPhase.Create,
                "summon" => VisualPhase.Summon, "armor" => VisualPhase.Armor,
                _ => throw new InvalidOperationException("sub-spell-recipes: unknown phase " + name),
            };
            static BlockType Block(string name) => name switch
            {
                "power" => BlockType.POWER, "trigger" => BlockType.TRIGGER,
                _ => throw new InvalidOperationException("sub-spell-recipes: unknown block " + name),
            };
            static VisualSource Source(string name) => name switch
            {
                "hero" => VisualSource.Hero, "effect" => VisualSource.Effect,
                _ => throw new InvalidOperationException("sub-spell-recipes: unknown source " + name),
            };
            static VisualTargets Targets(string name) => name switch
            {
                "resolved" => VisualTargets.Resolved, "none" => VisualTargets.None,
                _ => throw new InvalidOperationException("sub-spell-recipes: unknown targets " + name),
            };
            static int Keyword(string name) => name switch
            {
                "deathrattle" => (int)GameTag.DEATHRATTLE,
                "topdeck" => (int)GameTag.TOPDECK,
                "sigil" => (int)Actions.SigilRules.Sigil,
                _ => throw new InvalidOperationException("sub-spell-recipes: unknown trigger keyword " + name),
            };
            var result = new Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe>();
            foreach (var row in element.EnumerateArray())
            {
                VisualPhase phase = Phase(row.GetProperty("phase").GetString());
                string prefab = row.GetProperty("prefab").GetString();
                VisualTargets targets = row.TryGetProperty("targets", out var t) ? Targets(t.GetString()) : VisualTargets.Resolved;
                bool pulse = row.TryGetProperty("pulse", out var p) && p.GetBoolean();
                BlockType block = row.TryGetProperty("block", out var b) ? Block(b.GetString()) : BlockType.POWER;
                int keyword = row.TryGetProperty("keyword", out var k) ? Keyword(k.GetString()) : 0;
                int subOption = row.TryGetProperty("subOption", out var s) ? s.GetInt32() : -1;
                VisualSource source = row.TryGetProperty("source", out var src) ? Source(src.GetString()) : VisualSource.Hero;
                bool group = row.TryGetProperty("group", out var g) && g.GetBoolean();
                int effectIndex = row.TryGetProperty("effectIndex", out var e) ? e.GetInt32() : 0;
                // 亡语触发的默认起点是濒死单位：原 Add() 的补默认规则，留在引擎侧。
                if (block == BlockType.TRIGGER && keyword == (int)GameTag.DEATHRATTLE && source == VisualSource.Hero)
                    source = VisualSource.Dying;
                foreach (var card in row.GetProperty("cards").EnumerateArray())
                    result.Add((card.GetString(), block, effectIndex, subOption, keyword, phase),
                        new SubSpellRecipe(prefab, source, targets, pulse, group));
            }
            return result;
        }

        /// <summary>The recipe a power has when it resolves in its own POWER block.</summary>
        internal static SubSpellRecipe FindOwnPower(string sourceCard, VisualPhase phase) =>
            Recipes.TryGetValue((sourceCard, BlockType.POWER, 0, -1, 0, phase), out var recipe) ? recipe : null;

        internal static SubSpellRecipe Find(PowerHistoryBlockStart block, string sourceCard, VisualPhase phase)
        {
            if (block == null) return null;
            string identity = string.IsNullOrEmpty(block.EffectCardId) ? sourceCard : block.EffectCardId;
            return Recipes.TryGetValue((identity, block.BlockType, block.EffectIndex.GetValueOrDefault(),
                block.Index, block.TriggerKeyword.GetValueOrDefault(), phase), out var recipe) ? recipe : null;
        }
    }
}
