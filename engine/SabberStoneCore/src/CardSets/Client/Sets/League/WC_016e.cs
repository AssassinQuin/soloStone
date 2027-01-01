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

        // WC_016e：盯梢。本家打出一张牌之后查一次（不管对不对都撤掉自己）；回合结束还没等到也撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9c5f9c7df4dc）。
        [LeagueCard("WC_016e", 63698, Version = "9c5f9c7df4dc")]
        internal static void ConfigureWatch(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Grant)
                },
                new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task })
            };
        }
    }
}
