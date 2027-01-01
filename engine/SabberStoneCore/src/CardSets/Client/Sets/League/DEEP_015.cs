// 义肢假手（DEEP_015）：磁力+复生的 3/1 机械，卡面多一句「可以磁力吸附在机械或亡灵上」。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 义肢假手（DEEP_015，dbf 104524）：3 费 3/1 的死亡骑士稀有随从，机械。
    /// 卡面文本「磁力，复生 可以磁力吸附在机械或亡灵上。」
    /// MagneticRules 负责宿主资格，合并附魔传递攻血和复生。
    /// </summary>
    internal static partial class ProstheticHand
    {
        [LeagueCard("DEEP_015", 104524, Version = "f9a0f2d418f3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            Actions.MagneticRules.AllowHost(card, Race.UNDEAD);
            card.Power = new Power
            {
                PowerTask = new MagneticTask()
            };
        }
    }
}
