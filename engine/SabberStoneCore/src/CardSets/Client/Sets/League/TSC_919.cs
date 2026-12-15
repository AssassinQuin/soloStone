using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艾萨拉的哨兵（TSC_919，dbf 72212）：5 费 5/6 的中立普通随从。卡表文本「嘲讽。亡语：将一张沉没的哨兵置于你的牌库底。」
    /// 规则出处（Hearthstone Wiki 的 Azsharan Sentinel 页，2026-12-14 下载原页读过）：卡面「Taunt. Deathrattle: Put a
    /// 'Sunken Sentinel' on the bottom of your deck.」；补丁记录里没有卡面改动；页面没有备注一节。嘲讽在定义标签里。
    /// 沉没的哨兵（TSC_919t）是 5 费 5/6 圣盾/嘲讽/吸血的衍生牌；DeckZone.PutOnBottom 放到牌库底（ dredge 那条读底牌的路）。
    /// </summary>
    internal static class AzsharanSentinel
    {
        internal const int DbfId = 72212;
        internal const string Token = "TSC_919t";

        [LeagueCard("TSC_919", DbfId, Version = "95fd81ee72a7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) =>
                    controller.DeckZone.PutOnBottom(Entity.FromCard(controller, Cards.FromId(Token))))
            };
        }

        // 沉没的哨兵（TSC_919t，dbf 72213）：5 费 5/6 圣盾/嘲讽/吸血，数值和关键字都在定义里，没有行为。
        [LeagueCard(Token, 72213, Version = "bac23d4cb3b1")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
