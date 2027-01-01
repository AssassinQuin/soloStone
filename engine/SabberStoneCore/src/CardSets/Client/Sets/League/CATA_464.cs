using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class BlackwingExperiment
    {
        [LeagueCard("CATA_464", 122759, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[DeathContextRules.CaptureDeath] = 1;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                var spell = Entity.FromCard(c, Cards.FromId("CATA_464t"), new EntityData {
                    [GameTag.TAG_SCRIPT_DATA_NUM_1] = DeathContextRules.AttackAtDeath((IPlayable)s),
                    [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.AddHandPhase(c, spell);
            }) };
        }
    }
}
