using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A Hero Power that "Swaps each turn": Reno, Lone Ranger's magic bullets (Sets/League/WW_0700.cs). Dr. Boom, Mad Genius' Mech
    /// Suit powers carry the same sentence and keep their own card code (BoomsdayCardsGen, SpecificTask.GetRandomDrBoomHeroPower).
    /// Hearthstone Wiki, Swap effects (2026-12-13): "Cards that swap their effects usually have a triggered effect that denotes when
    /// their effects are swapped." and "This is the same for hero powers and other cards that say "Swaps each turn". These cards
    /// generate a new card in their place, instead of changing the original card's text."
    /// When the swap happens is written on Dr. Boom, Mad Genius' page only (2026-12-13), for powers with that same sentence: "The Hero
    /// Power does not switch until the end of turn.", "Note that though the hero powers read "Swaps each turn", the hero powers do not
    /// swap during the opponent's turn." and "Dr. Boom, Mad Genius will not change into the same Hero Power twice in a row, but it is
    /// otherwise chosen at random." Reno's bullets' pages say none of this. That they keep those three rules is a reading of the shared
    /// sentence (docs/WILD_LEAGUE_TRACKER.md, section 9).
    /// </summary>
    internal static class SwappingHeroPowerRules
    {
        /// <summary>
        /// The trigger a swapping Hero Power carries: at the end of its owner's turn the power in its place is replaced by another of
        /// <paramref name="pool"/>. TURN_END without EitherTurn is the owner's turn only (Trigger.Process).
        /// </summary>
        public static Trigger EachTurn(IReadOnlyList<string> pool) => new Trigger(TriggerType.TURN_END)
        {
            // Only the power that is in place swaps. A replaced power keeps its listener when some other path takes it out of
            // the slot (the engine removes a trigger when an entity leaves a zone, and a replaced power enters one), so the
            // listener itself checks that its owner is still the power in play.
            SingleTask = new CustomTask((g, c, s, t, k) =>
            {
                if (c.Hero.HeroPower == s) Replace(c, s, pool);
            })
        };

        /// <summary>
        /// Replaces the controller's Hero Power by a random one of <paramref name="pool"/>, never the card that is in place now.
        /// A new entity, through the engine's ReplaceHeroPower: the power that was in place goes to the setaside zone and its
        /// trigger is removed here, because nothing on that path removes it; the power that arrives gets its own trigger.
        /// </summary>
        public static void Replace(Controller controller, IEntity source, IReadOnlyList<string> pool)
        {
            controller.Hero.HeroPower?.ActivatedTrigger?.Remove();
            string current = controller.Hero.HeroPower?.Card.Id;
            string next;
            do
            {
                next = pool.Choose(controller.Game.Random);
            } while (next == current && pool.Count > 1);
            new ReplaceHeroPower(Cards.FromId(next)).Process(controller.Game, controller, source, null);
            HeroSwapRules.ActivateHeroPowerTrigger(controller.Hero);
        }
    }
}
