using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>Typed card modules keyed by dbfId, applied after legacy definitions are loaded.</summary>
    public static class EffectModules
    {
        private static readonly Dictionary<int, string> Modules = new Dictionary<int, string>();
        private static readonly IReadOnlyDictionary<int, string> Registry = new ReadOnlyDictionary<int, string>(Modules);
        public static IReadOnlyDictionary<int, string> ByDbfId { get { _ = Cards.Count; return Registry; } }

        // 联赛行为登记过的校正卡 id（RegisterId 记账，Loader.CardContainer 在 LeagueFacts.Bind 之后登记）。
        private static readonly List<string> LeagueIds = new List<string>();
        private static readonly IReadOnlyCollection<string> LeagueIdRegistry = new ReadOnlyCollection<string>(LeagueIds);
        public static IReadOnlyCollection<string> LeagueByCardId { get { _ = Cards.Count; return LeagueIdRegistry; } }

        internal static void Apply(Dictionary<string, Card> cards)
        {
            void Register(int dbfId, string id, Action<Card> configure = null) => RegisterModule(cards, dbfId, id, configure);
            Register(BuildABeast.DbfId, "ICC_828p", BuildABeast.Configure);

            ClassHeroes.Apply(Register);
            Adventures.DungeonRunCards.Apply(Register);
            Sets.Legacy.LegacyWildCards.Apply(Register);
            Sets.Legacy.LegacyLootCards.Apply(Register);
            Sets.DRG.DragonsCards.Apply(Register);
            Sets.ULDUM.UldumCards.Apply(Register);

            Sets.LocationCards.Apply(Register);
            WildModules.Apply(Register);
            // Per-set registries also define the collectible stress corpus.
            void RegisterStandard(int dbfId, string id, Action<Card> configure)
            {
                Register(dbfId, id, configure);
                StandardSets.Record(cards[id]);
            }
            Sets.BECards.Apply(RegisterStandard);
            Sets.CataclysmCards.Apply(RegisterStandard);
            Sets.EmeraldDreamCards.Apply(RegisterStandard);
            Sets.EscapeFromVioletHoldCards.Apply(RegisterStandard);
            Sets.TheLostCityCards.Apply(RegisterStandard);
            Sets.TimeTravelCards.Apply(RegisterStandard);
            // Current CORE cards whose legacy originals are unscripted register like Standard set cards.
            Sets.CoreNeutralACards.Apply(RegisterStandard);
            Sets.CoreNeutralBCards.Apply(RegisterStandard);
            Sets.CorePriestPaladinCards.Apply(RegisterStandard);
            Sets.CoreMageWarriorShamanCards.Apply(RegisterStandard);
            Sets.CoreDemonHunterCards.Apply(RegisterStandard);
            Sets.CoreHunterRogueCards.Apply(RegisterStandard);
            Sets.CoreDruidWarlockCards.Apply(RegisterStandard);
            Sets.CoreDeathKnightCards.Apply(RegisterStandard);

            StandardCardAttribute.Apply(RegisterStandard);

            // Components retain their data and legacy dynamic-card composition, not empty replacement powers.
            foreach (var component in BuildABeast.Components) Register(component.Key, component.Value);
        }

        /// <summary>
        /// 联赛卡的行为登记，在 <c>LeagueFacts.Bind</c> 之后调用（Loader.CardContainer）：那时校正版才存在。
        /// 校正卡的行为走 <c>RegisterId</c>（拿校正版配，新 Power 动不到注册表那张），联赛自己的新卡和代币走 <c>Register</c>。
        /// </summary>
        internal static void ApplyLeague(Dictionary<string, Card> cards)
        {
            void Register(int dbfId, string id, Action<Card> configure = null) => RegisterModule(cards, dbfId, id, configure);
            void RegisterId(string id, Action<Card> configure)
            {
                if (!Loader.LeagueFacts.TryGetCorrected(id, out var card))
                    throw new InvalidOperationException("League behaviour needs a corrected definition: " + id);
                configure(card);
                LeagueIds.Add(id);
            }
            Sets.League.LeagueCards.Apply(Register, RegisterId);
        }

        private static void RegisterModule(Dictionary<string, Card> cards, int dbfId, string id, Action<Card> configure)
        {
            var card = cards[id];
            if (card.AssetId != dbfId) throw new InvalidOperationException("Effect module identity mismatch: " + id);
            configure?.Invoke(card);
            if (card.Dormant != null) Actions.DormantRules.Validate(card, cards);
            Modules.Add(dbfId, id);
        }
    }
}
