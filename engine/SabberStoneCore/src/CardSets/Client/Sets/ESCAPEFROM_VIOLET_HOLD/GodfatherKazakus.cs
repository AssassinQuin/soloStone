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
        private static readonly string[] Components = Enumerable.Range(1,9).Select(i => "CAP_405t"+i).ToArray();
        private static OfflinePoolFilter Minions() => OfflinePoolFilter.Random(type:CardType.MINION,minCost:3,maxCost:3);
        [OfflinePool("CAP_405", 127067)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("trial-three-cost-minions",Minions(),new[] { "WARLOCK" }, destination: PoolDestination.Summon) };
        private static Card[] FirstOffers(Game g,Controller c,IEntity s,TaskStack stack) => Offers(g,0);
        private static Card[] SecondOffers(Game g,Controller c,IEntity s,TaskStack stack) => Offers(g,stack.Number1);
        private static Card[] Offers(Game g,int excluded)
        {
            var candidates=Components.Select(Cards.FromId).Where(c=>c.AssetId!=excluded).ToList();
            var offers=new Card[3];
            for(int i=0;i<3;i++) { int pick=g.Random.Next(candidates.Count);offers[i]=candidates[pick];candidates.RemoveAt(pick); }
            return offers;
        }
        private static void Generate(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            string id=stack.Playables.Last().Card.Id;
            var trial=Entity.FromCard(c,Cards.FromId(id.Substring(0,id.Length-1)),new EntityData {
                [GameTag.ZONE]=(int)Zone.HAND,[GameTag.CREATOR]=s.Id,[GameTag.DISPLAYED_CREATOR]=s.Id,
                [GameTag.MODULAR_ENTITY_PART_1]=stack.Number1,[GameTag.MODULAR_ENTITY_PART_2]=stack.Number2
            });
            Generic.AddHandPhase(c,trial);
        }
        private static readonly ISimpleTask Payload = new CustomTask((g,c,s,t,stack) => {
            foreach(var tag in new[] { GameTag.MODULAR_ENTITY_PART_1,GameTag.MODULAR_ENTITY_PART_2 })
            {
                if(g.State==State.COMPLETE) break;
                var component=Cards.FromAssetId(s[tag]);
                if(!Components.Contains(component.Id)) throw new InvalidOperationException("Trial has no valid saved component.");
                component.Power.PowerTask.Process(g,c,s,null,new TaskStack());
                g.DeathProcessingAndAuraUpdate();
            }
        });
 private static void ConfigurePart(Card card,ISimpleTask task) { card.Implemented=true;card.Power=new Power { PowerTask=task }; }
        private static void ForceAll(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var queue=g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable).Where(m=>!m.Untouchable && !m.IsDead)
                .Select(m=>(Body:m,Order:m.OrderOfPlay)).ToArray();
            for(int i=queue.Length-1;i>0;i--) { int j=g.Random.Next(i+1);var tmp=queue[i];queue[i]=queue[j];queue[j]=tmp; }
            var previous=g.CurrentEventData;
            try { foreach(var original in queue) {
                var attacker=original.Body;
                if(attacker.Zone!=attacker.Controller.BoardZone || attacker.OrderOfPlay!=original.Order || attacker.Untouchable || attacker.IsDead) continue;
                var defenders=g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable).Where(m=>m.Id!=attacker.Id && !m.Untouchable && !m.IsDead).ToArray();
                if(defenders.Length==0) continue;
                Generic.AttackBlock(attacker.Controller,attacker,defenders[g.Random.Next(defenders.Length)],true,true);
            } } finally { g.CurrentEventData=previous; }
        }
    }
}
