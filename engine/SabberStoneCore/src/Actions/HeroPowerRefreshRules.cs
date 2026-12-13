using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// "Refresh this" on a Hero Power: after the trigger's event the power that is in the slot can be used again this turn.
    /// <para>
    /// Source (read on the page on 2026-12-13): Ashfallen's Fury (AV_204p), its page: "+2 Attack this turn. After a friendly
    /// minion attacks, refresh this."; the page's mechanics list it as "Refresh Hero Power". The same wiki's Hero Power page:
    /// "Usually you can only use each Hero Power once per turn." and "some effects can modify the mana cost of Hero Powers or
    /// allow the use of a Hero Power multiple times per turn."; the power "flips back up" again "At the beginning of the
    /// player's turn", so a refresh only matters within the turn it happens in — the turn's own start re-readies every power
    /// anyway (<c>Model/Game.cs</c>, turn start: <c>foreach (var power in CurrentPlayer.HeroPowers) power.IsExhausted = false;</c>).
    /// Before this rule the engine had scattered <c>IsExhausted = false</c> writes and no named refresh (tracker section 9,
    /// Reno's bullet).
    /// </para>
    /// <para>
    /// "After a friendly minion attacks" is an AFTER_ATTACK listener with TriggerSource.MINIONS, which accepts a Minion owned
    /// by the trigger's controller only (Triggers/Trigger.cs) — the hero's own attack is not a friendly minion's, and an enemy
    /// minion's attack is not friendly. The listener rides on the power card itself (<c>HeroSwapRules.ActivateHeroPowerTrigger</c>
    /// arms it when the power enters the slot). A replaced power keeps its own listener, because the engine removes a trigger
    /// only when an entity leaves a zone and a replaced power is added to the setaside zone (docs/PITFALLS.md, "A replaced Hero
    /// Power keeps its own trigger"), so the task checks that its owner is still the power in play, as
    /// <see cref="SwappingHeroPowerRules"/> does.
    /// </para>
    /// </summary>
    internal static class HeroPowerRefreshRules
    {
        /// <summary>The Hero Power in the slot of <paramref name="controller"/> can be used again this turn.</summary>
        public static void Refresh(Controller controller)
        {
            var power = controller.Hero.HeroPower;
            if (power != null) power.IsExhausted = false;
        }

        /// <summary>
        /// The trigger a "After a friendly minion attacks, refresh this" Hero Power carries. Only the power that is in place
        /// refreshes: a replaced power's listener stays attached (see above) and must refresh nothing.
        /// </summary>
        public static Trigger AfterFriendlyMinionAttack() => new Trigger(TriggerType.AFTER_ATTACK)
        {
            TriggerSource = TriggerSource.MINIONS,
            SingleTask = new CustomTask((g, c, s, t, k) =>
            {
                if (c.Hero.HeroPower == s && s is HeroPower) Refresh(c);
            })
        };
    }
}
