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

        // 火焰祈咒（AV_258pt3，dbf 70521）：「对敌方英雄造成$6点伤害。每回合切换。」
        [LeagueCard("AV_258pt3", 70521, Version = "80da438e04c4")]
        internal static void ConfigureFire(Card card) => Invocation(card, new DamageTask(6, EntityType.OP_HERO));
    }
}
