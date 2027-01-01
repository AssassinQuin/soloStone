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
        [LeagueCard("CAP_405t4",132838, StandardModule = true)]
        internal static void Contraband(Card card) => ConfigurePart(card,new CustomTask((g,c,s,t,stack) => {
            for(int i=0;i<3 && g.State!=State.COMPLETE;i++) Generic.Draw(c);
        }));
    }
}
