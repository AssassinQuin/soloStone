using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BrukanOfTheElements
    {

        // 大地祈咒（AV_258pt，dbf 70519）：「召唤两个2/3并具有嘲讽的元素。每回合切换。」
        [LeagueCard("AV_258pt", 70519, Version = "883c5706ddc8")]
        internal static void ConfigureEarth(Card card) => Invocation(card, new SummonTask(Elemental, 2));
    }
}
