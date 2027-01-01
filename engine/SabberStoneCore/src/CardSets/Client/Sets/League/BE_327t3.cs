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
        [LeagueCard("BE_327t3",131121, StandardModule = true)]
        internal static void Stats(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var targets=c.BoardZone.Interactable.Where(m=>m.Id!=s.Id && !m.Untouchable && System.Math.Abs(m.ZonePosition-((IPlayable)s).ZonePosition)==1).ToArray();
                if(targets.Length==0) return;
                var chosen=targets[g.Random.Next(targets.Length)];
                Generic.AddEnchantmentBlock(g,Cards.FromId("BE_327te2"),(IPlayable)s,s,chosen.AttackDamage,chosen.Health);
            }) };
        }
    }
}
