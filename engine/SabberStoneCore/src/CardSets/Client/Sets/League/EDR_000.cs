using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class YseraEmeraldAspect
    {
        [LeagueCard("EDR_000", 113321, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Start of Game 改双方法力上限的特殊卡不生成）。
            StartOfGameRules.Declare(card,s=>{
                s.Controller[GameTag.MAXRESOURCES]+=5;
                s.Controller.Opponent[GameTag.MAXRESOURCES]+=5;
            });
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>Generic.ChangeManaCrystal(c,3,true)) };
        }
    }
}
