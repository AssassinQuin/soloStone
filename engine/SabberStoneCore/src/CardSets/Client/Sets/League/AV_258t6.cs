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

        // 土灵守护者（AV_258t6，dbf 70123）：2 费 2/3 的元素随从，嘲讽是卡表自带的标签，自己没有行为。
        [LeagueCard("AV_258t6", 70123, Version = "a90ceaf6c688")]
        internal static void ConfigureElemental(Card card)
        {
            card.Implemented = true;
        }
    }
}
