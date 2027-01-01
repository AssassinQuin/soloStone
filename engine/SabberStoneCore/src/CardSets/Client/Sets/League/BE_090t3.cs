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
    internal static partial class Kithix
    {
        [LeagueCard("BE_090t3", 130671, StandardModule = true)]
        internal static void Conquest(Card card) => ObjectiveRules.Declare(card, 2, new CustomTask((g,c,s,t,stack) => {
            foreach (var minion in c.BoardZone.GetAll().Cast<IPlayable>().Concat(c.HandZone).Concat(c.DeckZone).OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g,Cards.FromId("BE_090e1"),(IPlayable)s,minion);
        }));
    }
}
