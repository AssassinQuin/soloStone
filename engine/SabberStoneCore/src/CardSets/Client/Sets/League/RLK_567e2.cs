using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ShadowOfDemise
    {

        [LeagueCard("RLK_567e2", 86233, StandardModule = true)]
        internal static void ConfigureRecurrence(Card card)
        {
 card.Implemented = true;
            card.CopyHandTrigger = true; card.ExpiresOnHandExit = true;
            card.Power = new Power { RetainInHeldForm = true,
                Enchant = new Enchant(GameTag.SHIFTING_SPELL, EffectOperator.SET, 1),
                Trigger = new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var actor = (Enchantment)s; var held = (IPlayable)actor.Target;
                    if (held.Zone == c.HandZone && t is Spell && held.Id != t.Id)
                    {
                        var transformed = HandProgressRules.TransformHeld(held, t.Card, actor);
                        if (transformed != null) ObjectiveRules.CopyComposition(t, transformed);
                    }
                }) } };
        }
    }
}
