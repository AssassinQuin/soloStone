using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Dreamwarden
    {
        private static IPlayable[] Eligible(IPlayable source) => source.Controller.DeckZone
            .Where(p => p is Unknown || !source.Game.HistoryFacts.Query.StartedInDeck(p.Id, source.Controller.Id)).ToArray();
        private static bool HasNonoriginal(IPlayable source) => Eligible(source).Length != 0;
    }
}
