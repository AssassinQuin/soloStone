using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SpiritsOfTheForest
    {
        [LeagueCard("EDR_233a", 114370, StandardModule = true)]
        internal static void ConfigureWolves(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                for (int i=0;i<3 && !c.BoardZone.IsFull;i++)
                {
                    // This current-printing snapshot adds Undead/Beast without changing legacy Feral Spirit tokens.
                    var wolf = (Minion)Entity.FromCard(c, ClientOverlay.Snapshot("EX1_tk11"),
                        new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id,
                            [GameTag.CARDRACE] = 11, [(GameTag)2542] = 1 });
                    Generic.SummonBlock(g,wolf,-1,s);
                }
            }) };
        }
    }
}
