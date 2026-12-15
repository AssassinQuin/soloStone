using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 魔药始祖龙（SCH_711，dbf 59948）：8 费 8/8 的中立普通随从，龙/亡灵双种族。卡表文本「亡语：随机召唤一个法力值消耗为（7）的随从。」
    /// 规则出处（Hearthstone Wiki 的 Plagued Protodrake 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a random 7-Cost
    /// minion.」；补丁记录里卡面的最后一条改动是「Patch 25.0.0.158725 (2022-11-29): Minion types are now Dragon / Undead
    /// (previously: Dragon).」；页面没有备注一节。双种族由生成器从卡表写进定义行（主种族 CARDRACE + 副种族标签），IsRace 两边都认。
    /// 一只从「7 费随从」池里随机取（引擎的离线池，整个狂野范围）；池按本卡登记（OfflinePool）。
    /// </summary>
    internal static class PlaguedProtodrake
    {
        internal const int DbfId = 59948;

        [OfflinePool("SCH_711", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("7-cost-minion", OfflinePoolFilter.Random(type: CardType.MINION, minCost: 7, maxCost: 7),
                new[] { "NEUTRAL" }, destination: PoolDestination.Summon)
        };

        [LeagueCard("SCH_711", DbfId, Version = "324a409dae5e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    Card pick = context.PickRandomCard(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 7, maxCost: 7),
                        recipeDbfId: DbfId);
                    if (pick != null) context.Summon(pick.Id);
                })
            };
        }
    }
}
