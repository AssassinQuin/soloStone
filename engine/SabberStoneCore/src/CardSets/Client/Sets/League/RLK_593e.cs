using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LorthemarTheron
    {

        // 精英战术（RLK_593e，dbf 86384）：「Doubled Attack and Health.」攻血翻倍的乘法数值附魔。
        // 卡表行和大地母亲的恩泽（DEEP_036e）完全同文，指纹相同（bc34f3fdff00）。
        [LeagueCard("RLK_593e", EnchantDbfId, Version = "78f3fc7a60e4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2), Health.Effect(EffectOperator.MUL, 2)) };
        }
    }
}
