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
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MedivhTheHallowed
    {
        [LeagueCard("TIME_890",DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            card.Power=new Power {
                Aura=new AdaptiveCostEffect(s=>0,EffectOperator.SET,
                    new SelfCondition(s=>s.Controller.BoardZone.GetLocations().Any(l=>l.Card.Id=="TIME_890t2"))),
                PowerTask=new CustomTask((g,c,s,t,stack)=> {
                    var others=c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m=>m.Id!=s.Id && !m.Untouchable).ToArray();
                    foreach(var minion in others) minion.Silence();
                    foreach(var minion in others) minion.ToBeDestroyed=true;
                }) };
        }
    }
}
