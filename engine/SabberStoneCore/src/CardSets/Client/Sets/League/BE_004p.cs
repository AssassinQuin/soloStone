using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Rajh
    {
        [LeagueCard("BE_004p",132368, StandardModule = true)]
 internal static void Power(Card card) { card.Implemented = true; card.Power = new Power(); PassiveHeroPowerRules.Mark(card); } // 被动英雄技能：不可主动施放。
    }
}
