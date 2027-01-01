using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ChefNethrek
    {
        [LeagueCard("JAIL_860",126045, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Start of Game 设法力上限的特殊卡不生成）。
            card.Power=new Power();
            StartOfGameRules.Declare(card,s=>{
                var owner=s.Controller;
                if(owner.AppliedEnchantments?.Any(e=>e.Card.Id=="JAIL_860e")==true) return;
                var actor=Enchantment.GetInstance(owner,s,owner,Cards.FromId("JAIL_860e"));
                TurnQueueRules.Arm(actor,owner,5,atEnd:true);
                actor.Power.Trigger.Activate(actor);
            },owner=>owner.DeckZone.All(c=>c.Card.Cost<=3));
        }
    }
}
