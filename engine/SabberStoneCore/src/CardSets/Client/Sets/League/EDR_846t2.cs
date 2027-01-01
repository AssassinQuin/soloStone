using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Shaladrassil
    {
        [LeagueCard("EDR_846t2",115095, StandardModule = true)]
        internal static void CorruptedDream(Card card)
        {
            card.Implemented=true;
            card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}});
            card.Power=new Power {PowerTask=new CustomTask((g,c,s,t,stack)=>{
                if (t is not Minion minion) return;
                var owner = minion.Controller;
                minion.Zone.Remove(minion);
                minion.Reset();
                if (!Generic.ShuffleFromBoardIntoDeck(owner, s, minion))
                    owner.GraveyardZone.Add(minion);
            })};
        }
    }
}
