using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A counter: a card one player has in play holds it, and the next card of one type that the other player plays
    /// directly is removed from the game without taking effect.
    /// <para>
    /// Sources (read on the pages on 2026-12-13):
    /// </para>
    /// <list type="bullet">
    /// <item>
    /// The Hearthstone Wiki's Counter page: "Counter is an ability that causes the next card of a specified type played
    /// by the opponent to be removed from the game without taking effect." Its notes: "Countered cards are removed from
    /// the game and cannot be returned with Resurrection effects. Cards are countered before they enter play, and they
    /// will not activate on-play Triggered effects. Counters will only activate when the card is directly played. Cast
    /// spell effects will not be interrupted."
    /// </item>
    /// <item>
    /// The page of the first card that holds one, Blademaster Okani: "Battlecry: Secretly choose to Counter the next
    /// minion or spell your opponent plays while this is alive." Its notes: "When a card is countered, its effects do
    /// not activate. The card disappears and the mana crystals are wasted." "If there are two Blademasters Okanis on
    /// the battlefield with the same Counter, their effects work independently of each other. For example, if the player
    /// chose Minion Counter for both Blademaster Okanis, only the first one will go off when his condition is
    /// triggered, and the effect of second Blademaster Okani will not be triggered."
    /// </item>
    /// <item>
    /// The page of Objection!, its patch notes of 25.4.0.165029: "Fixed a bug where both Blademaster Okani and Objection
    /// can both Counter the same minion played (thus wasting one of the Counter effects)." So one card played uses up
    /// one counter.
    /// </item>
    /// <item>
    /// The community Advanced rulebook, the Spell Sequence: "Counterspell also triggers here - Counterspell will not
    /// stop triggers in this Phase, but will prevent the Overload and Spell Text Phase and send the spell to the
    /// Graveyard." The play's own triggers run first and the counter is judged after them, which is where the engine
    /// looks for a spell (<c>PlayCard.PlaySpell</c>, before its check of a countered spell).
    /// </item>
    /// </list>
    /// <para>
    /// Who holds one: a card that an effect armed (<see cref="Arm"/>; the state is a tag on that card, one bit for each
    /// type of card, so a card can hold a counter against a minion and one against a spell, and it lasts as long as the
    /// card is in play), or a Secret that is one by its definition (<see cref="Card.Counters"/>; it lasts as long as it
    /// is in the Secret zone). A spell cast by an effect does not go through the play, so it is never stopped. Where a
    /// play is judged: <c>PlayCard</c>, a minion before it enters play and a spell after the play's own triggers. A
    /// countered minion raises no trigger of the play at all.
    /// </para>
    /// <para>
    /// Which one goes off when several are held against the same card: the one that entered play first (the page's "the
    /// first one"); the engine stamps the order of play on a minion when it enters the board and on a Secret when it
    /// enters the Secret zone.
    /// </para>
    /// <para>
    /// 近似：the triggers of a countered minion's play. The patch notes of Objection! of 36.4.0.250339 say that another
    /// Secret "after your opponent plays a minion" resolves when the minion is countered ("Fixed a bug where Objection!
    /// could trigger before Double Cross, preventing Double Cross from resolving correctly"), and the rulebook lets the
    /// triggers of a countered spell's On Play Phase run; a minion that never entered play raises none in the engine.
    /// </para>
    /// <para>
    /// Readings, listed in the tracker's section 9: a silenced holder keeps its counter (the card says "while this is
    /// alive"; the pages on Counter, on the card and on Silence say nothing of it).
    /// </para>
    /// </summary>
    internal static class CounterRules
    {
        /// <summary>Game tag on a card in play: the counters it holds, one bit for each type of card.</summary>
        internal const GameTag Armed = (GameTag)34820;

        /// <summary>The bit of a type of card in <see cref="Armed"/>.</summary>
        public static int Bit(CardType type)
        {
            switch (type)
            {
                case CardType.MINION: return 1;
                case CardType.SPELL: return 2;
                default: throw new NotSupportedException($"No counter against a {type} is defined.");
            }
        }

        public static bool IsInternalTag(GameTag tag) => tag == Armed;

        /// <summary>A card in play is armed against the next card of that type its owner's opponent plays.</summary>
        public static void Arm(IPlayable holder, CardType type) => holder[Armed] |= Bit(type);

        /// <summary>The card holds a counter against the next card of that type its owner's opponent plays.</summary>
        public static bool Holds(IPlayable card, CardType type) => (card[Armed] & Bit(type)) != 0;

        /// <summary>
        /// Of the counters the opponent of <paramref name="player"/> holds against a card of that type, the holder that
        /// entered play first; null when there is none. Nothing is taken here: <see cref="Take"/> goes off with it, and a
        /// Secret that has to know beforehand whether it will be the one taken asks this.
        /// </summary>
        internal static IPlayable First(Controller player, CardType type)
        {
            var opponent = player.Opponent;
            int bit = Bit(type);
            // 「奥秘不会被揭示」（Actions/SecretRevealRules，规则出处在那里）：场上有一张声明了它的随从时，秘密区
            // 里这份反制（一张秘密）不激活、不翻开；武装在随从身上的反制不是秘密，照常。
            bool blocked = SecretRevealRules.RevealBlocked(player.Game);
            return opponent.SecretZone.Where(secret => secret.Card.Counters == type && !blocked).Cast<IPlayable>()
                .Concat(opponent.BoardZone.Where(minion => (minion[Armed] & bit) != 0))
                .OrderBy(held => held.OrderOfPlay).FirstOrDefault();
        }

        /// <summary>
        /// The counter the opponent of <paramref name="player"/> holds against <paramref name="played"/>: of several, the
        /// holder that entered play first. It goes off and its holder is returned; null when there is none. Called once
        /// per play, where the play is judged.
        /// </summary>
        internal static IPlayable Take(Controller player, IPlayable played)
        {
            int bit = Bit(played.Card.Type);
            IPlayable holder = First(player, played.Card.Type);
            if (holder is Spell revealed) Reveal(revealed);
            else if (holder != null) holder[Armed] &= ~bit;
            return holder;
        }

        // 秘密翻开后离开秘密区，同引擎里秘密触发完的走法（MoveToGraveYard 任务）。
        private static void Reveal(Spell secret)
        {
            secret[GameTag.REVEALED] = 1;
            secret.Controller.GraveyardZone.Add(secret.Zone.Remove(secret));
            secret.Game.TriggerManager.OnSecretRevealedTrigger(secret);
        }
    }
}
