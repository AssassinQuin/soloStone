using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MugZee
    {
        [LeagueCard("JAIL_800", 126416, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Start of Game 选英雄技能的特殊卡不生成）。
            card.Power = new Power();
            StartOfGameRules.Declare(card, source => {
                var c = source.Controller;
                bool mug = c.DeckCards.Count(x => x.Type == CardType.MINION) == 1;
                bool zee = c.DeckCards.All(x => x.Type != CardType.SPELL);
                if (mug) new ReplaceHeroPower(Cards.FromId("JAIL_800hp1")).Process(c.Game,c,source,null);
                if (zee)
                {
                    if (mug) BasicHeroPowerRules.InstallSecondary(c,source,"JAIL_800hp2");
                    else new ReplaceHeroPower(Cards.FromId("JAIL_800hp2")).Process(c.Game,c,source,null);
                }
                Refresh(c);
            });
        }
    }
}
