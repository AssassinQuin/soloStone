using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Flashback
    {
        [LeagueCard("TIME_711e",122828, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.Attack_N(1)) };
        }
    }
}
