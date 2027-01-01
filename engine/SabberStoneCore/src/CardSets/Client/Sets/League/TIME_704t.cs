using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class HighborneMentor
    {
        [LeagueCard("TIME_704t",122590, StandardModule = true)]
        internal static void ConfigurePupil(Card card)
        {
 card.Implemented=true;
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,PayloadRules.FirstReference);
            TaughtSpellRules.ConfigureBattlecry(card);
        }
    }
}
