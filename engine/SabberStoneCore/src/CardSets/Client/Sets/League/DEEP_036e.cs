using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Therazane
    {

        // 大地母亲的恩泽（DEEP_036e，dbf 104574）：「Doubled Attack and Health.」乘法数值附魔。
        [LeagueCard("DEEP_036e", 104574, Version = "78f3fc7a60e4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2), Health.Effect(EffectOperator.MUL, 2)) };
        }
    }
}
