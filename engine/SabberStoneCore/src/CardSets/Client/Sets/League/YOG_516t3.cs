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

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class YoggSaronUnleashed
    {

        // 触须攒聚（YOG_516t3，dbf 101037）：「用 1/1 的混乱触须填满你的手牌。」钱袋的写法：手牌满就停。
        // 触须自己的战吼（施放一个随机法术、改良未来的触须）在它自己的行为里（ChaoticTendril）。
        [LeagueCard("YOG_516t3", 101037, Version = "1881aa4a4d1f")]
        internal static void ConfigureSwarm(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                while (!c.HandZone.IsFull && g.State != State.COMPLETE)
                    if (!Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(Tendril)))) break;
            }) };
        }
    }
}
