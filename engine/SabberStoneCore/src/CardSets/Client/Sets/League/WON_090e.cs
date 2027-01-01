using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Pebbled
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1401258fa9d2）。
        [LeagueCard("WON_090e", 102900, Version = "1401258fa9d2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡表给这张附魔带了 TAG_ONE_TURN_EFFECT（回合末被引擎整个撤走），可它的活儿在
            // 自己人的下回合开始才算（那时才把欠的过载转成锁着的）：把这个标签清掉，
            // 让附魔活到那一刻，触发完自己 Remove。
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 0;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        // 两个都清：引擎把 Owed 转成 Locked 的时点可能在这触发之前或之后，清两个总有一个对的。
                        c.OverloadLocked = 0;
                        c.OverloadOwed = 0;
                        ((Model.Entities.Enchantment)s).Remove();
                    })
                }
            };
        }
    }
}
