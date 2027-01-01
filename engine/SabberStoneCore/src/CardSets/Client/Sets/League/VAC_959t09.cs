using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Griftah
    {

        // 伪劣灵动护符（VAC_959t09）：抽三张之后随机弃掉手牌里的两张（抽来的三张里通常在其中）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 63ecbf81aef2）。
        [LeagueCard("VAC_959t09", 109042, Version = "63ecbf81aef2")]
        internal static void ConfigureDrawPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 3; i++) Generic.Draw(c);
                var hand = c.HandZone.ToArray();
                for (int i = 0; i < 2 && hand.Length > 0; i++)
                {
                    var pick = hand[g.Random.Next(hand.Length)];
                    hand = hand.Where(p => p != pick).ToArray();
                    Generic.DiscardBlock.Invoke(c, pick);
                }
            }) };
        }
    }
}
