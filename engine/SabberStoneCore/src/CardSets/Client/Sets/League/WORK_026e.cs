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
    internal static partial class Burndown
    {

        // 燃烧记号（WORK_026e，dbf 113338）：挂在燃烧的牌上，离手即熄灭（ExpiresOnHandExit），在手的
        // 每个自己回合结束递减，减到 0 销毁（手牌直进墓地，不触发弃牌效果）。计时写法照 KeeperOfFlame
        // （FIR_928e3）：CopyHandTrigger 让挂着的触发活着，触发只在记号主人的回合结束点亮（不带 EitherTurn）。
        [LeagueCard("WORK_026e", FireDbfId, Version = "5edf4e8264f5")]
        internal static void ConfigureFire(Card card)
        {
            card.Implemented = true;
            card.CopyHandTrigger = true;
            card.ExpiresOnHandExit = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(BurnOut) }
            };
        }
    }
}
