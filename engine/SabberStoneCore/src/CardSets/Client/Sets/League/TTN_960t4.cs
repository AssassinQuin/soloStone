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

        // 军团入侵！（TTN_960t4，dbf 97709）：「之后从扭曲虚空召唤的恶魔具有 +2 生命和嘲讽。」给友方传送门挂 Fel Fueled
        // （TTN_960t4e2），之后从它出来的小鬼、地狱火带 TTN_960t4e。已经在场的不加（Wiki：only affects demons summoned
        /// from the Twisting Nether on later turns）。多个传送门时取最左边一个（Wiki 的优先级规则——各找各开的门、
        // 没有门共享——一扇门时等价；近似的注释在报告里）。
        [LeagueCard("TTN_960t4", 97709, Version = "55a9f7d2436b")]
        internal static void ConfigureLegionInvasion(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var portal = FriendlyPortal(c);
                if (portal == null) return;
                // 近似：多个传送门时影响哪一个，照位置取第一个；Wiki 的规则按「谁开的门归谁」，一扇门（常态）时等价。
                Generic.AddEnchantmentBlock(g, Cards.FromId(FelFueledPortal), (IPlayable)s, portal);
                portal[FelFueledTag] = 1;
            }) };
        }
    }
}
