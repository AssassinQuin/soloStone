using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A running count of what has happened in a game so far, kept on each player as tags: the cards drawn, the cards played,
    /// the cards destroyed. A card that asks "for each time a card was …" reads these; nothing is read back from a history.
    /// <para>
    /// Sources (read on the page on 2026-12-13):
    /// </para>
    /// <list type="bullet">
    /// <item>
    /// The first card that needs it, The Ceaseless Expanse (GDB_142), its page: "Costs (1) less for each time a card was drawn,
    /// played, or destroyed." Its notes: "This card is also discounted by cards that are destroyed from the deck, such as through
    /// Altar of Fire, not just cards destroyed on the battlefield."
    /// </item>
    /// <item>
    /// The engine's own ledger of a game (HistoryFacts) has a fact for a card played and for a minion that died, and none for a
    /// draw as such: it records a draw as a hand entry or as a burn, and a card drawn and cast at once is neither. So the count is
    /// kept where each event happens.
    /// </item>
    /// <item>
    /// The same wiki's Draw page, on the opening of a game: "The initial hand and mulligan at the start of the game also draws
    /// 3-4 randomly selected cards, although this takes place before regular game mechanics become active and do not trigger
    /// effects related to card drawing." So a draw counts from the game's own play on (<see cref="DrawCompleted"/>).
    /// </item>
    /// <item>
    /// The same page, on a full hand: "Overdraw also does not count as card draw for game purposes, since the game never attempts
    /// to draw the card into the hand, but rather destroys it since there is no room." So a burnt card is one destroyed card and
    /// no draw (<see cref="Overdrawn"/>).
    /// </item>
    /// </list>
    /// <para>
    /// What counts as one: a draw is completed once the game's own play has begun and the card enters the hand
    /// (<c>Draw.CompleteDraw</c>); a card goes through the play (<c>PlayCard</c>); a minion dies (both death settlements of
    /// <c>Game</c>); a location is retired; a weapon leaves its hero (<c>Hero.RemoveWeapon</c>, destroyed or replaced by another
    /// weapon); a card drawn on a full hand (<c>Generic.AddHand</c>); a card that is not in play is destroyed
    /// (<c>Generic.DestroyCardBlock</c> and the places that make the same move by hand: a rejected offer, a minion destroyed in a
    /// deck). Each reports the owner of the card at that moment.
    /// A card that leaves play any other way (discarded, returned to a hand, transformed, removed from the game, or a generated
    /// card that finds the hand full) is not destroyed.
    /// </para>
    /// <para>
    /// 近似：a Secret that is destroyed is not counted.
    /// </para>
    /// <para>
    /// Whether the other player's events count is not written on the card's page: <see cref="Of"/> answers one player's count and
    /// <see cref="Both"/> adds both, and the card chooses (the reading is listed in the tracker's section 9).
    /// </para>
    /// </summary>
    internal static class GameCountersRules
    {
        /// <summary>Game tag on a player: the cards it has drawn this game.</summary>
        internal const GameTag Drawn = (GameTag)34810;

        /// <summary>Game tag on a player: the cards it has played this game.</summary>
        internal const GameTag Played = (GameTag)34811;

        /// <summary>Game tag on a player: the cards it owned that were destroyed this game.</summary>
        internal const GameTag Destroyed = (GameTag)34812;

        /// <summary>
        /// Game tag on a player: the attacks its hero has made this game. The count lives where the engine commits an
        /// attack (<c>Actions/Attack.cs</c>, the two sites that write <c>NumAttacksThisTurn</c>), so an attack the engine
        /// counts is one counted here.
        /// </summary>
        internal const GameTag HeroAttacks = (GameTag)34813;

        /// <summary>
        /// A draw was completed for <paramref name="player"/>. The opening hand and the mulligan are dealt before the game's own
        /// play begins (its step is still one of the opening steps) and are not draws.
        /// </summary>
        public static void DrawCompleted(Game game, Controller player)
        {
            if (game.Step < Step.MAIN_BEGIN) return;
            player[Drawn]++;
        }

        /// <summary>
        /// A card could not enter the full hand of <paramref name="player"/>. A drawn one is not a draw but a destroyed card;
        /// any other one was not generated at all and counts nowhere.
        /// </summary>
        public static void Overdrawn(Controller player, bool drawn)
        {
            if (!drawn) return;
            player[Drawn]--;
            player[Destroyed]++;
        }

        public static void CardPlayed(Controller player) => player[Played]++;

        public static void CardDestroyed(Controller player) => player[Destroyed]++;

        /// <summary>
        /// The hero of <paramref name="player"/> made one attack. An attack that dealt no damage is still one (Kurtrus,
        /// Demon-Render's page, Patch 23.0.0.135540 (2022-04-05): "Fixed a bug where Kurtrus, Demon-Render would not
        /// upgrade if the attack did not cause damage (such as attacking into a Divine Shield or a Bulwark of Azzinoth).",
        /// and Patch 22.2.0.130051 (2022-01-25) for the same rule on the demons); being attacked is not attacking (the
        /// same page, 2022-04-08: "Fixed a bug where Kurtrus, Demon-Render counted times your hero was attacked as well
        /// as times you attacked with your hero.").
        /// </summary>
        public static void HeroAttacked(Controller player) => player[HeroAttacks]++;

        /// <summary>One player's count.</summary>
        public static int Of(Controller player, GameTag counter) => player[counter];

        /// <summary>Both players' counts added.</summary>
        public static int Both(Game game, GameTag counter) => game.Player1[counter] + game.Player2[counter];

        public static bool IsInternalTag(GameTag tag) => tag == Drawn || tag == Played || tag == Destroyed || tag == HeroAttacks;
    }
}
