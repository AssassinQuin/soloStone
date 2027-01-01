using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ShroudOfConcealment
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bf690141aca3）。
        [LeagueCard("WC_016", 63358, Version = "bf690141aca3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var drawn = stack ?? new TaskStack();
                new DrawMinionTask(Race.INVALID, 2, addToStack: true).Process(game, controller, source, target, drawn);
                foreach (IPlayable card in drawn.Playables ?? new List<IPlayable>())
                    Watch(game, controller, (IPlayable)source, card);
            }) };
        }
    }
}
