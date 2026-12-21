using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Build-37 Bonus Effects; provisional rules/wire are documented in docs/design/bonus.md.</summary>
    public static class BonusEffects
    {
        internal const GameTag State = (GameTag)38000;
        public const GameTag Elusive = (GameTag)1211;
        public const GameTag Keyword1 = (GameTag)4161;
        public const GameTag Keyword2 = (GameTag)4162;
        private static readonly (GameTag Keyword, string Actor)[] KeywordActors = {
            (GameTag.TAUNT, "TTN_719e1"), (GameTag.WINDFURY, "TTN_719e3"),
            (GameTag.DIVINE_SHIELD, "TTN_719e"), (GameTag.POISONOUS, "TTN_719e4"),
            (Elusive, "TTN_719e5"), (GameTag.RUSH, "TTN_719e2"),
            (GameTag.LIFESTEAL, "TTN_719e7"), (GameTag.REBORN, "TTN_719e6") };
        public static IReadOnlyList<GameTag> Pool { get; } = Array.AsReadOnly(KeywordActors.Select(entry => entry.Keyword).ToArray());
        private static readonly Dictionary<GameTag, string> ActorsByKeyword =
            KeywordActors.ToDictionary(entry => entry.Keyword, entry => entry.Actor);
        private static readonly Dictionary<string, GameTag> KeywordsByActor =
            KeywordActors.ToDictionary(entry => entry.Actor, entry => entry.Keyword, StringComparer.Ordinal);

        internal static bool RetainActor(Card card) => KeywordsByActor.ContainsKey(card.Id)
            || card.Id == "BE_996e" || card.Id == "JAIL_101e" || card.Id == "TLC_465e";

        // 带状态：显式记了状态标签的，或者身上挂着关键词对标签的（扭曲巨兽那类）——问标签，不点名卡。
        internal static bool HasState(Minion minion)
            => minion[State] != 0 || minion[Keyword1] != 0 || minion[Keyword2] != 0;

        public static bool Active(Minion minion, GameTag keyword) => keyword == Elusive
            ? minion.CantBeTargetedBySpells && minion.CantBeTargetedByHeroPowers : minion[keyword] > 0;

        public static GameTag[] Eligible(Minion minion) => minion.Untouchable ? Array.Empty<GameTag>() : Pool.Where(k => !Active(minion, k)
            && (k != GameTag.RUSH || minion.Game.CurrentPlayer == minion.Controller
                && minion.NumAttacksThisTurn == 0 && !minion.CanAttack)).ToArray();

        public static int GiveRandom(Minion target, IPlayable source, int count)
        {
            if (target == null || source == null || target.Game != source.Game) throw new ArgumentException("Bonus Effect requires one game.");
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            int given = 0;
            for (; given < count; given++)
            {
                var eligible = Eligible(target);
                if (eligible.Length == 0) break;
                Give(target, source, eligible[target.Game.Random.Next(eligible.Length)]);
            }
            return given;
        }

        private static void Give(Minion target, IPlayable source, GameTag keyword)
        {
            target[State] = 1;
            if (!ActorsByKeyword.TryGetValue(keyword, out string actor))
                throw new ArgumentException("Unknown Bonus Effect keyword.", nameof(keyword));
            Generic.AddEnchantmentBlock(target.Game, Cards.FromId(actor), source, target);
            target.AppliedEnchantments.Last()[State] = 1;
            if (keyword == GameTag.REBORN) target[GameTag.HAS_BEEN_REBORN] = 0;
        }

        public static void ConfigureEnchantment(Card card)
        {
            if (!KeywordsByActor.TryGetValue(card.Id, out var keyword))
                throw new ArgumentException("Unknown Bonus Effect enchantment.");
            card.Implemented = true;
            Cards.DeclareLegacyPoolExclusion(card);
            card.Power = new Power { Enchant = keyword == Elusive
                ? new Enchant(Effects.CantBeTargetedBySpellsAndHeroPowers)
                : new Enchant(keyword, EffectOperator.SET, 1) };
        }

        internal static void Set(Minion target, GameTag keyword, bool active)
        {
            if (keyword == Elusive) target.CantBeTargetedBySpells = active;
            else if (keyword == GameTag.RUSH) target.IsRush = active;
            else if (keyword == GameTag.WINDFURY) target.HasWindfury = active;
            else target[keyword] = active ? 1 : 0;
        }

        public static int Steal(Minion thief, Minion victim)
        {
            if (thief == null || victim == null || thief.Game != victim.Game) throw new ArgumentException("Bonus Effect theft requires one game.");
            var stolen = Pool.Where(k => Active(victim, k)).ToArray();
            if (stolen.Length == 0) return 0;
            victim[State] = 1;
            foreach (var keyword in stolen)
            {
                // Native overrides remove only keyword components; external auras retain their own contribution.
                Set(victim, keyword, false);
                Give(thief, thief, keyword);
            }
            return stolen.Length;
        }

        internal static void CopyState(IPlayable source, IPlayable destination)
        {
            if (!(source is Minion original) || !(destination is Minion copy)
                || !HasState(original)) return;
            foreach (var keyword in Pool)
            {
                bool active = keyword == Elusive
                    ? original._modifiedCantBeTargetedBySpells ?? original.Card.CantBeTargetedBySpells
                    : keyword == GameTag.TAUNT ? original._modifiedTaunt ?? original.Card.Taunt
                    : original.GetNativeGameTag(keyword) > 0;
                Set(copy, keyword, active);
            }
            copy[GameTag.HAS_BEEN_REBORN] = source[GameTag.HAS_BEEN_REBORN];
            copy[State] = source[State];
            if (source[Keyword1] != 0 || source[Keyword2] != 0)
            {
                copy[Keyword1] = source[Keyword1]; copy[Keyword2] = source[Keyword2];
            }
        }
    }
}
