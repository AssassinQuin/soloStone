using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艾尔文野猪（SW_075）：联赛里的亡语是「本局若你有过 10 只艾尔文野猪死亡，
    /// 装备一把 15/3 的锯齿符文剑」。文本里的 (0/10) 是计数。
    /// 口径（负责人 2026-12-09）：只数同一个玩家一方死掉的艾尔文野猪，对面死掉的不算。
    /// 计数从对局历史事实里读（引擎自己的「本局死了几只」途径，不存额外的计数器）：
    /// 死亡事实在亡语入队前就写进历史（Game.GraveYard 里先 Facts.Died 再 ActivateTask），
    /// 所以第十只自己的死亡在它自己的亡语结算时已经数得上。
    /// </summary>
    internal static class ElwynnBoar
    {
        internal const int DbfId = 64723;

        private static int BoarDeaths(IPlayable source) => source.Game.HistoryFacts.Query.Deaths()
            .Count(f => f.ControllerId == source.Controller.Id && f.DefinitionKnown
                && f.Definition.ReadDefinition().Id == "SW_075");

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b17a883e957c）。
        [LeagueCard("SW_075", 64723, Version = "b17a883e957c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 文本里的 (0/10)：客户端显示的计数同样从历史事实里算。
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, BoarDeaths);
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(source => BoarDeaths(source) >= 10),
                    new WeaponTask("SW_075t"))
            };
        }
    }
}
