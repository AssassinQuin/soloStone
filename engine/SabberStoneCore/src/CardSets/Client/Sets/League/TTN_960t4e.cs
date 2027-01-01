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

        // 邪能灌注（TTN_960t4e，dbf 100112）：「+2 生命和嘲讽。」挂在从小鬼、地狱火身上。生命用带类型的
        // Health.Effect（普通 Effect 写标签，随从的血不读它）；嘲讽照引擎里附魔给嘲讽的惯例用 SET（ADD 写不进 HasTaunt）。
        [LeagueCard("TTN_960t4e", 100112, Version = "48f9e7044bf0")]
        internal static void ConfigureFelFueled(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2), new Effect(GameTag.TAUNT, EffectOperator.SET, 1)) };
        }
    }
}
