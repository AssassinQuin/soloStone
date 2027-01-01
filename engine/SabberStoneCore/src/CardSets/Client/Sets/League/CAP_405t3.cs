using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GodfatherKazakus
    {
        [LeagueCard("CAP_405t3",132843, StandardModule = true)]
        internal static void Smuggling(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            for(int i=0;i<2 && !c.Opponent.HandZone.IsEmpty;i++) {
                var stolen=c.Opponent.HandZone[g.Random.Next(c.Opponent.HandZone.Count)];
                using var historyTransfer=g.Facts.CardTransfer(stolen,c.Opponent.Id,Zone.HAND,s);
                using var transfer=TemporaryRules.PreserveHandTransfer(stolen);
                if(stolen.OngoingEffect is SabberStoneCore.Auras.AdaptiveCostEffect cost) cost.Remove();
                c.Opponent.HandZone.RemoveForTrade(stolen);
                stolen.Controller=c;stolen[GameTag.CONTROLLER]=c.PlayerId;
                Generic.AddHandPhase(c,stolen);
            }
        }));
    }
}
