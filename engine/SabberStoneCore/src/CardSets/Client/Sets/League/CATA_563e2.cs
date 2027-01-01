using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CracklingCloudstrider
    {
        [LeagueCard("CATA_563e2", 122998, StandardModule = true)]
        internal static void ConfigureCapture(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = ComplexTask.Create(GetCapturedCardTask.Task,
                new PlayTask(PlayType.SPELL, true)) };
        }
    }
}
