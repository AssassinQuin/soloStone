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

        // WC_016e2：潜行一回合。施法者自己的回合结束数到第二次（这个回合末、下个回合末）时撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 317a245cecb4）。
        [LeagueCard("WC_016e2", 71680, Version = "317a245cecb4")]
        internal static void ConfigureStealth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (TurnQueueRules.Tick(source, atEnd: true))
                            RemoveEnchantmentTask.Task.Process(game, controller, source, null, stack);
                    })
                }
            };
        }
    }
}
