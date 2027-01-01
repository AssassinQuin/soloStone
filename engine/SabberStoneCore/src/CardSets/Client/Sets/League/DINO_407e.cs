using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MirrexTheCrystalline
    {
        [LeagueCard("DINO_407e", 118482, StandardModule = true)]
        internal static void ConfigureRecurrence(Card card)
        {
 card.Implemented = true;
            card.CopyHandTrigger = true; card.ExpiresOnHandExit = true;
            card.Power = new Power { RetainInHeldForm = true,
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var actor = (Enchantment)s; var held = (IPlayable)actor.Target;
                    if (held.Zone != c.HandZone || !(t is Minion)) return;
                    var result = HandProgressRules.TransformHeld(held, t.Card, actor);
                    if (result == null) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DINO_407e2"), result, result);
                }) } };
        }
    }
}
