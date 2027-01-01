using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SargerasTheDestroyer
    {

        // 地狱火！（TTN_960t3，dbf 97708）：「从扭曲虚空召唤两个 6/6 的地狱火。」没有友方传送门就什么都不做
        // （技能照常算用过，Wiki：被召唤的萨格拉斯技能能用、没传送门就没效果）。地狱火也是「从扭曲虚空召唤的恶魔」，
        // 军团入侵在先就带 +2 生命和嘲讽——这是我的读法（Wiki 只说「demons summoned from the Twisting Nether」，地狱火的
        // 卡面自己也叫「from the Twisting Nether」），报告里记了。
        [LeagueCard("TTN_960t3", 97708, Version = "e15a07bc4965")]
        internal static void ConfigureInferno(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var portal = FriendlyPortal(c);
                if (portal == null) return;
                SummonFromTheNether(g, c, portal, Infernal, 2);
            }) };
        }
    }
}
