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

        // 火焰祈咒的法术衍生牌（AV_258t3，dbf 67817）：0 费法术，「对敌方英雄造成6点伤害。」
        [LeagueCard("AV_258t3", 67817, Version = "e133cb5e78c5")]
        internal static void ConfigureFireSpell(Card card) => Spell(card, new DamageTask(6, EntityType.OP_HERO));
    }
}
