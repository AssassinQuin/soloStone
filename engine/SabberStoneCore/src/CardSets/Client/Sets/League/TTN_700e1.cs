using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ContainmentUnit
    {

        // 磁力合并后的附魔（TTN_700e1，dbf 98178）：「Deathrattle: Summon a random 8-Cost minion.」磁力合并走
        // MagneticTask 的「卡牌 ID + e」附魔：数值是脚本标签（合并过去的攻血），亡语和本体一样是随机 8 费。
        [LeagueCard("TTN_700e1", 98178, Version = "49d5a955c4c5")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true },
                DeathrattleTask = SummonRandomEight(),
            };
        }
    }
}
