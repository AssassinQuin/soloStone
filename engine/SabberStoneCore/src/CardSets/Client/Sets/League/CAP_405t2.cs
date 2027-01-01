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
        [LeagueCard("CAP_405t2",132849, StandardModule = true)]
        internal static void Conspiracy(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            var candidates=c.Opponent.BoardZone.Interactable.Where(m=>!m.Untouchable && !m.IsDead).ToArray();
            if(candidates.Length>0) new ControlTask(EntityType.TARGET).Process(g,c,s,candidates[g.Random.Next(candidates.Length)]);
        }));
    }
}
