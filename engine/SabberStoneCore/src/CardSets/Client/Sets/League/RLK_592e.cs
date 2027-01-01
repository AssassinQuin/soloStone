using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Invincible
    {

        // 无敌的缰绳（RLK_592e，dbf 86369）：「+5/+5。」数值附魔，外加嘲讽（SET 才到得了 HasTaunt）。
        [LeagueCard("RLK_592e", 86369, Version = "a1f9f8fe98e3")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(5), Effects.Health_N(5), Effects.TauntEff) };
        }
    }
}
