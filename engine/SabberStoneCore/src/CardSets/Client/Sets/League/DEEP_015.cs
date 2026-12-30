// 义肢假手（DEEP_015）：磁力+复生的 3/1 机械，卡面多一句「可以磁力吸附在机械或亡灵上」。
using SabberStoneCore.Enchants;
// 挂钩点：单卡 PowerTask = MagneticTask（引擎现有磁力只认机械目标，「亡灵」一半见类注释）。
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 义肢假手（DEEP_015，dbf 104524）：3 费 3/1 的死亡骑士稀有随从，机械。
    /// 卡面文本「磁力，复生 可以磁力吸附在机械或亡灵上。」
    /// 页面机制口径（Hearthstone Wiki 对应卡页已读，无 Rulings 节，机制标签 Magnetic/Reborn）：磁力与复生都是卡表行里
    /// 的关键字（MODULAR/REBORN），引擎按标签原生结算；磁力的吸附动作归 MagneticTask。
    /// 已知缺口：MagneticTask 的吸附候选硬编码只认 MECHANICAL，卡面「或亡灵」的一半没有引擎钩子——机械旁照常融合，
    /// 亡灵旁当前按普通随从落场；需要引擎侧给 MagneticTask 开候选池钩子才能补全（另报主会话，不在单卡里私改）。
    /// 卡面文本以卡表行（enUS）为准。
    /// </summary>
    internal static class ProstheticHand
    {
        [LeagueCard("DEEP_015", 104524, Version = "2b2da1e79d92")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = new MagneticTask()
            };
        }

        // 磁力合并后的附魔（DEEP_015e，dbf 104525，行文本「Increased stats.」）：MagneticTask 的
        // 「卡牌 ID + e」附魔，数值是脚本标签（合并过去的攻血），羁押装置 TTN_700e1 的同一条。
        [LeagueCard("DEEP_015e", 104525, Version = "3aa47d086059")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true }
            };
        }
    }
}
