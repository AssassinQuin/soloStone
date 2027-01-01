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
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LadyAzshara
    {
        [LeagueCard("TIME_211a",120204, StandardModule = true)]
        internal static void Option(Card card)
        {
 card.Implemented=true;
            string keep=card.Id=="TIME_211a"?"TIME_211t2":"TIME_211t1";
            string destroy=card.Id=="TIME_211a"?"TIME_211t1":"TIME_211t2";
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                foreach(var location in c.HandZone.Concat(c.DeckZone).Concat(c.BoardZone.GetLocations()).ToArray())
                {
                    if(location.Card.Id==keep) Generic.ChangeEntityBlock(c,location,Cards.FromId(keep+"t"),true);
                    if(location.Card.Id==destroy || location.Card.Id==destroy+"t")
                    {
                        if(location.Zone==c.BoardZone) ((BoardObject)location).Destroy();
                        else c.GraveyardZone.Add(location.Zone.Remove(location));
                    }
                }
            }) };
        }
    }
}
