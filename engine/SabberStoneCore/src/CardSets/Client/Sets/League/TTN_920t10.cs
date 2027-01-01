// 利刃（TTN_920t10）单卡行为文件：1 费法术，造成 3 点伤害（无目标即引擎口径随机敌人）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97695）；本体天才米米尔隆（TTN_920）随机获取它。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>利刃（TTN_920t10）：1 费法术，「造成 3 点伤害」。无目标：引擎口径随机敌人
    /// （RandomTask 取 ENEMIES，写法同巨型猫头鹰 AV_704）；$3 照行走法术伤害口径。</summary>
    internal static class MimironsBlades
    {
        [LeagueCard("TTN_920t10", 97695, Version = "65c954667aab")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new RandomTask(1, EntityType.ENEMIES),
                new DamageTask(3, EntityType.STACK, true)) };
        }
    }
}
