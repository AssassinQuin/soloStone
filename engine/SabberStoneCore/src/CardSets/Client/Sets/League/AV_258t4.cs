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

        // 闪电祈咒的法术衍生牌（AV_258t4，dbf 67818）：0 费法术，「对所有敌方随从造成2点伤害。」
        [LeagueCard("AV_258t4", 67818, Version = "4d5cb01ec433")]
        internal static void ConfigureLightningSpell(Card card) => Spell(card, new DamageTask(2, EntityType.OP_MINIONS));
    }
}
