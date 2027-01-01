// 义肢假手（DEEP_015）：磁力+复生的 3/1 机械，卡面多一句「可以磁力吸附在机械或亡灵上」。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ProstheticHand
    {

        // 磁力合并后的附魔（DEEP_015e，dbf 104525，行文本「Increased stats.」）：MagneticTask 的
        // 「卡牌 ID + e」附魔，数值是脚本标签（合并过去的攻血），羁押装置 TTN_700e1 的同一条。
        [LeagueCard("DEEP_015e", 104525, Version = "3aa47d086059")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0),
                    new Effect(GameTag.REBORN, EffectOperator.SET, 1),
                    new Effect(GameTag.HAS_BEEN_REBORN, EffectOperator.SET, 0)) { UseScriptTag = true }
            };
        }
    }
}
