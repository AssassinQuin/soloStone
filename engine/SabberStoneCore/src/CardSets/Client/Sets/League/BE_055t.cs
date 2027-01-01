using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Archaedas
    {

        [LeagueCard("BE_055t", 132338, StandardModule = true)]
        internal static void ConfigureWeapon(Card card)
        {
 card.Implemented = true;
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, PayloadRules.WeaponSpellReference);
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new CustomTask((g, c, s, t, stack) => PayloadRules.CastWeaponSpell((IPlayable)s))
            } };
        }
    }
}
