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
        [LeagueCard("CAP_405t5",132844, StandardModule = true)]
        internal static void Shiv(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            foreach(var m in c.BoardZone.GetAll().Cast<IPlayable>().Concat(c.HandZone).OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g,Cards.FromId("CAP_405t5e"),(IPlayable)s,m);
        }));
    }
}
