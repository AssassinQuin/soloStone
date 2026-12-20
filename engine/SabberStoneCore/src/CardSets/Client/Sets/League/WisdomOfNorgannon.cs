using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 诺甘农的智慧（TTN_085，dbf 97132）：5 费法术。「抽两张牌。在本局对战中，你每施放过一个
    /// 不同派系的法术，本牌的法力值消耗便减少（1）点。」费用走 AdaptiveCostEffect（可变式，
    /// 照「每施放一个法术减 1」的 Kara 前例），减幅从对局历史事实里的施放记录按派系去重计数
    /// （只数本玩家亲手施放、结算完成的，派系标签为 0 的不数）。
    /// </summary>
    internal static class WisdomOfNorgannon
    {
        internal const int DbfId = 97132;

        /// <summary>本玩家本局施放过、结算完成的法术派系种数。</summary>
        internal static int SchoolsCast(Controller controller) => controller.Game.HistoryFacts.Query.Casts()
            .Where(f => f.ControllerId == controller.Id && f.CasterKind == HistoryCastKind.Player
                && f.Outcome == HistoryCastOutcome.Completed)
            .Select(f => f.SpellSchool)
            .Where(school => school > 0)
            .Distinct()
            .Count();

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2435200e6a9e）。
        [LeagueCard("TTN_085", 97132, Version = "2435200e6a9e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DrawTask(2),
                Aura = new Auras.AdaptiveCostEffect(p => SchoolsCast(p.Controller))
            };
        }
    }
}
