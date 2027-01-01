using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enums;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class FollowTheEvidence
    {
        private static ISimpleTask Payload() => new CustomTask((g, c, s, t, stack) => {
            if (!c.Opponent.DeckZone.IsFull) {
                var imp = Entity.FromCard(c.Opponent, Cards.FromId("CAP_400t2t"));
                imp[GameTag.DISPLAYED_CREATOR] = s.Id;
                Generic.ShuffleIntoDeck(c.Opponent, s, imp);
            }
            FollowRules.Handoff((IPlayable)s, "CAP_402e");
        });
    }
}
