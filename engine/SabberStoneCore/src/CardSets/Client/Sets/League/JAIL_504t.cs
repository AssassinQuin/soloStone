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

        [LeagueCard("JAIL_504t", 127152, StandardModule = true)]
        internal static void Jade(Card card)
        {
            Mark(card); card.Power = new Power { PowerTask = ComplexTask.Create(new TempManaTask(1), ComplexTask.SummonJadeGolem(SummonSide.DEFAULT)) };
        }
    }
}
