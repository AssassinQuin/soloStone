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

        // 大地祈咒的法术衍生牌（AV_258t，dbf 67815）：0 费法术，「召唤两个2/3并具有嘲讽的元素。」
        [LeagueCard("AV_258t", 67815, Version = "fb8dab38f1b1")]
        internal static void ConfigureEarthSpell(Card card) => Spell(card, new SummonTask(Elemental, 2));
    }
}
