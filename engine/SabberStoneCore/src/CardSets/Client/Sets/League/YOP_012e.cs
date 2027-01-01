using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Deathwarden
    {

        // 静逝无声（YOP_012e）：这张牌的亡语不会触发（纯附魔，摘掉走守望者的清账）。
        [LeagueCard("YOP_012e", 68064, Version = "56cf89f58b59")]
        internal static void ConfigureMute(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 0)) };
        }
    }
}
