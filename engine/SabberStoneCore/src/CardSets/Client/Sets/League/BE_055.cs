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

        [LeagueCard("BE_055", 129245, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/BE_055/v1",
                new DiscoverThenContinueTask(SpellPool(), recipeDbfId: 129245),
                new CustomTask((g, c, s, t, stack) => {
                    var selected = stack.Playables.SingleOrDefault();
                    if (selected == null) return;
                    var spell = selected.Card; int cost = selected.Cost;
                    Generic.RemoveFromZone(c, selected);
                    var weapon = (Weapon)Generic.ChangeEntityBlock(c, selected, Cards.FromId("BE_055t"), true);
                    CostRules.AddModifier(weapon, EffectOperator.SET, cost);
                    PayloadRules.StoreCard(weapon, PayloadRules.WeaponSpell, spell,
                        PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
                    // The client builds "cast '{0}'" once, when the weapon is shown in hand, from its tag 2 read as an
                    // ENTITY id, and does not rebuild on later tag-2 deltas: set the display before the hand phase.
                    weapon.Card.UpdateHistoryDisplays(weapon);
                    Generic.AddHandPhase(c, weapon);
                    stack.Playables.Clear();
                })) };
        }
    }
}
