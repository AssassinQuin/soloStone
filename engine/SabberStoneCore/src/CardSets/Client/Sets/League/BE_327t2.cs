using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TomeTranslator
    {
        [LeagueCard("BE_327t2",129237, StandardModule = true)]
        internal static void Missiles(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<6;i++)
                {
                    var targets=c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m=>m.Id!=s.Id && !m.Untouchable && !m.IsDead).ToArray();
                    if(targets.Length==0) break;
                    Generic.DamageCharFunc((IPlayable)s,targets[g.Random.Next(targets.Length)],1,false);
                    g.DeathProcessingAndAuraUpdate();
                }
            }) };
        }
    }
}
