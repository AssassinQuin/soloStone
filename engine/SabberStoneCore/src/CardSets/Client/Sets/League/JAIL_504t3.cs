// 艾雅，玉莲帮主（JAIL_504）在开局声明后手，战吼替换幸运币。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AyaLotusKingpin
    {
        [LeagueCard("JAIL_504t3", 127154, StandardModule = true)]
        internal static void Kabal(Card card)
        {
            Mark(card); card.Entourage = new[] { "JAIL_504t3p" };
            card.Power = new Power { PowerTask = ComplexTask.Create(new TempManaTask(1), new CustomTask((g,c,s,t,stack) => {
                var parts = AssembleRules.Take(g, Ingredients.Select(Cards.FromId).ToList(), 2);
                Generic.DrawCard(c, GeneratedDefinitionRules.Potion(parts[0], parts[1]));
            })) };
        }
    }
}
