using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 造物协议（TTN_430，dbf 97261）：2 费牧师法术。「发现你牌库里的一张随从牌的复制。熔锻：再获取一张复制。」
    /// 熔锻是手牌动作（Actions/HandActionRules）：在手里花 2 费换成熔锻版 TTN_430t。
    /// 发现走引擎的发现续接（DecisionSpellTask + DiscoverThenContinueTask）：选项从自己牌库里的随从牌里抽三张不同的
    /// （同名的两张算一个选项，牌库不动），选中的是一张复制，从搁置区进手牌；熔锻版再往手里加一张。
    /// 牌库里没有随从就不开选择。
    /// </summary>
    internal static class CreationProtocol
    {
        [LeagueCard("TTN_430", 97261, Version = "a373e65a02c3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ForgeTarget = "TTN_430t";
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-430-creation-protocol/v1",
                // 卡面说「发现」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                new DiscoverThenContinueTask(DeckMinionOffers, DiscoverRealRules.PrepareDiscover), ToHand(1)) };
        }

        // 熔锻后的造物协议（TTN_430t）：发现的复制到手，再获取一张它的复制。
        [LeagueCard("TTN_430t", 97264, Version = "1277ac46ba74")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-430t-creation-protocol-forged/v1",
                new DiscoverThenContinueTask(DeckMinionOffers, DiscoverRealRules.PrepareDiscover), ToHand(2)) };
        }

        private static Card[] DeckMinionOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var minions = c.DeckZone.Where(p => p.Card.Type == CardType.MINION).Select(p => p.Card).Distinct().ToArray();
            return minions.Length == 0 ? Array.Empty<Card>() : new EffectContext(g, c.Id, s.Id, null, k).SampleDistinct(minions, 3);
        }

        private static ISimpleTask ToHand(int copies) => new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != c.SetasideZone) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            for (int i = 1; i < copies; i++) Generic.AddHand(c, Entity.FromCard(c, chosen.Card));
        });
    }
}
