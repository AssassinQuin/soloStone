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
        [LeagueCard("CAP_405t7",132851, StandardModule = true)]
        internal static void Perjury(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            foreach(var m in c.HandZone.OfType<Minion>().ToArray()) Generic.AddEnchantmentBlock(g,Cards.FromId("CAP_405t7e"),(IPlayable)s,m);
        }));
    }
}
