using SabberStoneCore.Enums;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A choice posed while a turn starts is answered before the turn goes on: the turn's draw and everything after it
    /// wait for it, whether the choice comes from an objective or from a "start of turn" trigger.
    /// <para>
    /// Sources (read on the pages on 2026-12-13):
    /// </para>
    /// <list type="bullet">
    /// <item>
    /// Community Advanced rulebook, the structure of a turn: "Start of Turn Phase: All 'start of turn' Triggers
    /// (including Corruption and Nightmare and Competitive Spirit) are Queued and resolved. … Hearthstone checks for
    /// win/loss/draw. Draw a Card Phase: Your opponent draws one card, and any consequences are resolved now."
    /// The phases follow one another, so nothing of the draw phase runs while a trigger's choice is still open.
    /// </item>
    /// <item>
    /// Sphere of Sapience (SCH_259), the first card that needs it, its page's notes: "At the of start of the turn, the
    /// player is shown a Discover scene with two cards. The first is the card to be drawn normally, while the second is
    /// A New Fate." … "To draw a different card, the player chooses A New Fate. Doing this costs 1 Durability of the
    /// weapon, and the first card is then put on the bottom of the deck."
    /// </item>
    /// </list>
    /// <para>
    /// How: <c>Game.MainStartTriggers</c> runs the start of a turn in two stages, the objectives and then the
    /// "start of turn" triggers, and records in <see cref="Waiting"/> the stage a pending choice stopped it in.
    /// The answer calls <c>Game.ResumeTurnStart</c>, which goes on from that stage: an objective's stage runs the
    /// objectives again, which skip the ones that already ticked; the trigger stage is already finished by then,
    /// because draining the task queue is part of answering. Nothing that ran runs a second time.
    /// </para>
    /// <para>
    /// A card poses such a choice the way it poses any other one: a trigger whose task is a suspendable recipe
    /// (<c>SuspendableTask</c>, <c>DecisionSpellTask</c>). The card names nothing of this class.
    /// </para>
    /// </summary>
    internal static class TurnStartChoiceRules
    {
        /// <summary>
        /// Game tag: 0 the start of the turn is not waiting; 1 a choice is pending in the objectives; 2 in the
        /// "start of turn" triggers or after them.
        /// </summary>
        internal const GameTag Waiting = (GameTag)32902;

        /// <summary>The objectives are not finished: the answer runs them again before anything else.</summary>
        internal const int Objectives = 1;

        /// <summary>The objectives are finished: only the rest of the sequence is left.</summary>
        internal const int Triggers = 2;

        public static bool IsInternalTag(GameTag tag) => tag == Waiting;
    }
}
