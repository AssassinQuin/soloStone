using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AshalonRidgeGuardian
    {
        [LeagueCard("TLC_229t14e", 120779, StandardModule = true)]
        internal static void Memory(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
            QuestRules.RegisterPlayedMinionEffect(120779, Apply);
        }
    }
}
