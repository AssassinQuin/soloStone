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
    /// 倒带（ETC_532，dbf 90592）：1 费法术。「发现你在本局对战中施放过的其他法术的一张复制。」
    /// 选项来自对局历史事实里的施放记录（本玩家亲手施放、结算完成的法术，按定义去重），复制的
    /// 就是选项实体本身（CreateChoiceCards 建的新实体）；一场里没施放过别的法术就不开选择。
    /// </summary>
    internal static class Rewind
    {
        internal const int DbfId = 90592;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f5bbd05463f2）。
        [LeagueCard("ETC_532", 90592, Version = "f5bbd05463f2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("league/etc-532-rewind/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    s.Game.HistoryFacts.Query.Casts()
                        .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                            && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown
                            && f.Definition.ReadDefinition().Type == CardType.SPELL)
                        .GroupBy(f => f.Definition.DbfId)
                        .Select(group => group.First().Definition.ReadDefinition())
                        .ToArray(),
                    // 卡面说「发现」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                    DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null) return;
                    Generic.RemoveFromZone(c, chosen);
                    Generic.AddHandPhase(c, chosen);
                })) };
        }
    }
}
