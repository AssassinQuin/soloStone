using System;
using System.Collections.Generic;
using System.Linq;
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
    internal static class Ghuun
    {
        [LeagueCard("BE_287",130341, StandardModule = true, Version = "b5acb7d5f08c")]
        internal static void Configure(Card card)
        {
 card.Implemented=true;card.ConsumesHistory=true;
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Budget);
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                int budget=Budget((IPlayable)s);
                for(int i=0;i<budget;i++)
                {
                    var enemies=c.Opponent.BoardZone.Interactable.Where(m=>!m.Untouchable).Cast<ICharacter>()
                        .Append(c.Opponent.Hero).Where(e=>!e.IsDead).ToArray();
                    if(enemies.Length==0) break;
                    int lowest=enemies.Min(e=>e.Health);
                    var tied=enemies.Where(e=>e.Health==lowest).ToArray();
                    var victim=tied[g.Random.Next(tied.Length)];
                    Generic.AddEnchantmentBlock(g,Cards.FromId("BE_287e2"),(IPlayable)s,victim);
                    HealthLossRules.MarkIfDepleted(victim);
                    Generic.AddEnchantmentBlock(g,Cards.FromId("BE_287e"),(IPlayable)s,s);
                }
            }) };
        }
        private static int Budget(IPlayable source)=>6+source.Game.HistoryFacts.Query.CompletedPlays()
            .Where(f=>f.ControllerId==source.Controller.Id && f.DefinitionKnown).Sum(f=>f.Definition.Materialize()[GameTag.COST_BLOOD]);
        [LeagueCard("BE_287e",130637, StandardModule = true)]
        internal static void Boon(Card card)
        { card.Implemented=true;card.Power=new Power { Enchant=new Enchant(Effects.Health_N(1)) }; }
        [LeagueCard("BE_287e2",131129, StandardModule = true)]
        internal static void Curse(Card card)
        { card.Implemented=true;card.Power=new Power { Enchant=new Enchant(Effects.Health_N(-1)) }; }
    }
}
