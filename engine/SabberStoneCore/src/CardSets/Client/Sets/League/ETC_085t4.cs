using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MovementOfGluttony
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5454c348f87d）。
        [LeagueCard("ETC_085t4", 94743, Version = "307ce98babeb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var minions = c.HandZone.Where(p => p.Card.Type == CardType.MINION)
                    .Concat(c.DeckZone.Where(p => p.Card.Type == CardType.MINION))
                    .Concat(c.BoardZone.Interactable).ToArray();
                if (minions.Length == 0) return;
                new EffectContext(g, c.Id, s.Id).GiveBuff(minions[g.Random.Next(minions.Length)].Id, "ETC_085e2");
            }) };
        }
    }
}
