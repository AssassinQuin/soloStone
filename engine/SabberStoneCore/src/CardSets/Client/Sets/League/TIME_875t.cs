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
    internal static partial class GaronaHalforcen
    {
        [LeagueCard("TIME_875t",119815, StandardModule = true)]
        internal static void Llane(Card card)
        {
 card.Implemented=true;
            StartOfGameRules.Declare(card, source=> {
                source.Zone.Remove(source);
                source.Controller=source.Controller.Opponent;
                source[GameTag.CONTROLLER]=source.Controller.PlayerId;
                Generic.ShuffleIntoDeck(source.Controller,source,source);
            }, neverOpening:true);
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> {
                Generic.Draw(c);
                var llane=(Minion)s;
                if(llane.Zone!=c.BoardZone) return;
                c.BoardZone.Remove(llane); llane.Reset();
                Generic.ShuffleFromBoardIntoDeck(c,s,llane);
            }) };
        }
    }
}
