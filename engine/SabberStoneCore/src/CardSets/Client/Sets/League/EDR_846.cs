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
        [LeagueCard("EDR_846",115090, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.QualifiesDreams = true; // 梦境资格声明：合格状态由 CostRules 在施放/复制时按这个声明记录。
            card.PoweredUpWhen(CostRules.QualifiedHeldDreams);
            var dreams = new[]{"DREAM_01","DREAM_02","DREAM_03","DREAM_04","DREAM_05"}
                .Select(SabberStoneCore.Loader.ClientOverlay.Snapshot).ToArray();
            foreach(var dream in dreams) dream.UseBehaviourFrom(Cards.FromId(dream.Id));
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                string[] ids = CostRules.QualifiedDreams((IPlayable)s)
                    ? new[]{"EDR_846t3","EDR_846t4","EDR_846t5","EDR_846t2","EDR_846t1"}
                    : new[]{"DREAM_01","DREAM_02","DREAM_03","DREAM_04","DREAM_05"};
                // Delivery order, including overflow, is randomized independently for each cast.
                for(int i=ids.Length-1;i>0;i--){int j=g.Random.Next(i+1);var swap=ids[i];ids[i]=ids[j];ids[j]=swap;}
                g.OnRandomHappened(true);
                foreach(string id in ids) Generic.AddHandPhase(c,Entity.FromCard(c,dreams.FirstOrDefault(d => d.Id == id) ?? Cards.FromId(id),
                    new EntityData { [GameTag.DISPLAYED_CREATOR]=s.Id }));
            }) };
        }
    }
}
