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
    internal static partial class MovementOfPride
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7604cc0ddf22）。
        [LeagueCard("ETC_085t2", 91964, Version = "7604cc0ddf22")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var minions = c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                if (minions.Length == 0) return;
                int highest = minions.Max(p => p.Card.Cost);
                var tied = minions.Where(p => p.Card.Cost == highest).ToArray();
                var drawn = Generic.Draw(c, tied[g.Random.Next(tied.Length)]);
                new EffectContext(g, c.Id, s.Id).GiveBuff(drawn.Id, "ETC_085e");
            }) };
        }
    }
}
