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

        // 闪电祈咒（AV_258pt4，dbf 70522）：「对所有敌方随从造成$2点伤害。每回合切换。」
        [LeagueCard("AV_258pt4", 70522, Version = "9cecc2107cc1")]
        internal static void ConfigureLightning(Card card) => Invocation(card, new DamageTask(2, EntityType.OP_MINIONS));
    }
}
