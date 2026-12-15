using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 过气明星（ETC_349，dbf 91872）：6 费 5/5 的中立史诗随从，亡灵。卡表文本「亡语：随机召唤一个来自过去的法力值消耗为（5）的随从。」
    /// 规则出处（Hearthstone Wiki 的 Unpopular Has-Been 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a random 5-Cost
    /// minion from the past.」；补丁记录里卡面的最后一条改动是「Patch 26.0.0.170824 (2023-04-04): Added.」；
    /// Notes：「For general notes on how "from the past" works, see Toki, Time-Tinker#Notes.」——Toki 页（同日下载读过）：
    /// 「generates a random legendary minion from any card set that has become exclusive to Wild format」，「from the past」
    /// 就是「只在狂野的卡组」；本卡在其上再加「5 费随从」（不限传说）。引擎的 PoolScope.Past 就是这个范围，
    /// OfflinePoolDeclarations.PastFiveCostMinion() 现成（同一过滤、同一范围）；池按本卡登记（OfflinePool）。
    /// </summary>
    internal static class UnpopularHasBeen
    {
        internal const int DbfId = 91872;

        [OfflinePool("ETC_349", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("past-5-cost-minion", OfflinePoolDeclarations.PastFiveCostMinion(), new[] { "NEUTRAL" },
                destination: PoolDestination.Summon)
        };

        [LeagueCard("ETC_349", DbfId, Version = "f50d5980709a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    Card pick = context.PickRandomCard(OfflinePoolDeclarations.PastFiveCostMinion(), recipeDbfId: DbfId);
                    if (pick != null) context.Summon(pick.Id);
                })
            };
        }
    }
}
