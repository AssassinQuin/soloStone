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

        // 登记还在进行时也能问（上面的属性会先等注册表建完，而登记时注册表正在建）。
        internal static bool HasModule(int dbfId) => Modules.ContainsKey(dbfId);

        // 晚期登记的联赛卡：卡牌 ID 和写成时对照的版本指纹（基础定义卡没有卡表行，Version 是 null）。league-versions 这个 proof 拿它和卡当前的版本比。
        internal static readonly List<(string Id, string Version)> LeagueVersions = new List<(string, string)>();

        // 经 ApplyLeague 的 Register 登记过的 dbfId：和引擎自带的行为分开记，生成器的对表靠它分“手写的联赛卡”和“引擎自带的”。
        private static readonly HashSet<int> LeagueModules = new HashSet<int>();
        internal static bool HasLeagueModule(int dbfId) => LeagueModules.Contains(dbfId);

        // 只在装载层绑定具体卡类，核心结算只调用规则阶段。
        internal static readonly Actions.CardLifecycleRules Lifecycle = new Actions.CardLifecycleRules(
            Sets.AzalinaSoulsever.PrepareDecks, Sets.MugZee.Refresh, Sets.GennCursedKing.Refresh,
            Sets.DeathwingWorldbreaker.Refresh, Sets.Isiset.Refresh, Sets.Isiset.FreezeGate);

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

            CardRegistration.Apply(standardModule: true, RegisterStandard);

            // Components retain their data and legacy dynamic-card composition, not empty replacement powers.
            foreach (var component in BuildABeast.Components) Register(component.Key, component.Value);
        }

        /// <summary>
        /// 联赛卡的行为登记，在自带定义都装好之后调用（Loader.CardContainer）：卡表是唯一数据源，每张卡只有
        /// 一份定义，行为一律配在注册表那张上（2026-12-21 双版本退役，RegisterId/校正版已删）。
        /// </summary>
        internal static void ApplyLeague(Dictionary<string, Card> cards)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                RegisterModule(cards, dbfId, id, configure);
                LeagueModules.Add(dbfId);
            }
            CardRegistration.Apply(standardModule: false, Register);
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
