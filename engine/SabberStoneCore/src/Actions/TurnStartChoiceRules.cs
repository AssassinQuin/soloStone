using SabberStoneCore.Enums;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A decision posed while a turn starts or ends is answered before anything goes on: the triggers after the one that
    /// left it wait for the answer, and so does the rest of the turn (its draw, or the next turn). A decision is an effect
    /// suspended in the Resolution or an old-style choice of either player.
    /// <para>
    /// Sources (read on the pages on 2026-12-13):
    /// </para>
    /// <list type="bullet">
    /// <item>
    /// Community Advanced rulebook, the structure of a turn: "End of Turn Phase: All 'end of turn' Triggers (as well as
    /// the special case Shadow Madness) are Queued and resolved." … "It is now your opponent's turn." … "Start of Turn
    /// Phase: All 'start of turn' Triggers (including Corruption and Nightmare and Competitive Spirit …) are Queued and
    /// resolved." … "Draw a Card Phase: Your opponent draws one card, and any consequences are resolved now."
    /// A trigger is resolved once its own choice is made, and the phases follow one another, so no later trigger and
    /// nothing of the next phase runs while a trigger's choice is still open.
    /// </item>
    /// <item>
    /// Sphere of Sapience (SCH_259), the first card that needs it, its page's notes: "At the of start of the turn, the
    /// player is shown a Discover scene with two cards. The first is the card to be drawn normally, while the second is
    /// A New Fate." … "To draw a different card, the player chooses A New Fate. Doing this costs 1 Durability of the
    /// weapon, and the first card is then put on the bottom of the deck."
    /// </item>
    /// </list>
    /// <para>
    /// How: the triggers of a turn's start or of its end are a batch that resolves one trigger at a time. When one leaves
    /// a decision pending, the batch stops there and the rest of it waits (<c>Game.ProcessBatch</c>,
    /// <c>GameEventBus.RaiseBatch</c>): the end-of-turn triggers execute as they are reached and hold the rest of their
    /// dispatch, the queued ones hold the rest of the queue. The turn does not go on either: its start records in
    /// <see cref="Waiting"/> the stage it stopped in, its end records <see cref="EndBatch"/>. The answer calls
    /// <c>Game.ResumeHeld</c>, which goes on with the batch until it stops again, and then <c>Game.ResumeTurnStart</c> or
    /// <c>Game.ResumeTurnEnd</c>. Nothing that ran runs a second time.
    /// </para>
    /// <para>
    /// A card poses such a choice the way it poses any other one: a trigger whose task is a suspendable recipe
    /// (<c>SuspendableTask</c>, <c>DecisionSpellTask</c>), or an old-style one. The card names nothing of this class.
    /// </para>
    /// </summary>
    internal static class TurnStartChoiceRules
    {
        /// <summary>
        /// Game tag: 0 the start and the end of the turn are not waiting; 1 a choice is pending in the objectives; 2 in the
        /// "start of turn" triggers or after them; 3 in the "end of turn" triggers.
        /// </summary>
        internal const GameTag Waiting = (GameTag)32902;

        /// <summary>The objectives are not finished: the answer runs them again before anything else.</summary>
        internal const int Objectives = 1;

        /// <summary>The objectives are finished: only the rest of the sequence is left.</summary>
        internal const int Triggers = 2;

        /// <summary>The end of the turn: its end-of-turn triggers are not finished, the rest waits for the answer.</summary>
        internal const int EndBatch = 3;

        public static bool IsInternalTag(GameTag tag) => tag == Waiting;
    }
}
