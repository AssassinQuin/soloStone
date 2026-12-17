using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 幽影猫头鹰（DMF_060，dbf 61461）：7 费 4/4 野兽的德鲁伊普通随从，突袭。卡表文本「突袭 在本局对战中，你每施放一个
    /// 法术，本牌的法力值消耗便减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Umbral Owl 页，2026-12-15 下载原页读过）：卡面「Rush. Costs (1) less for each spell
    /// you've cast this game.」；补丁记录只有一行「Patch 19.0.0.65614 (2020-11-12): Added.」，此后没有改动；页面没有备注
    /// 一节。突袭的标签在定义行里（791），卡自己不用写。
    /// 「本局对战中你施放过几个法术」走对局历史的施放记录（HistoryFacts.Query.Casts），口径同狂语渔夫（CATA_529，
    /// Sets/CATACLYSM/RavenousFelfisher.cs，同一机制的已实现近邻 0.81）：算自己完成的、从手里打出或重复施放的法术；
    /// 被反制的、由效果施放的、打出即抽到的不算。费用随计数的自适应光环（AdaptiveCostEffect）挂在这张牌自己身上，只在
    /// 手牌里生效（GeneratedDefinitionRules 的规则），每次读费用时按当时的计数现算——手牌里的这张随每一次施放当场降价。
    /// </summary>
    internal static class UmbralOwl
    {
        internal const int DbfId = 61461;

        [LeagueCard("DMF_060", DbfId, Version = "6a432f9f68da")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ConsumesHistory = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Casts()
                .Count(f => f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed
                    && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat))) };
        }
    }
}
