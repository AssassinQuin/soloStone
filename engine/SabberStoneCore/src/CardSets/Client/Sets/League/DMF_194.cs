// 赤鳞驯龙者（DMF_194）亡语只从己方牌库抽龙。
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class RedscaleDragontamer
    {
        [LeagueCard("DMF_194", 61305, Version = "7135e0f1794f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((game, owner, source, target, stack) => {
                var context = new EffectContext(game, owner.Id, source.Id, target?.Id, stack);
                context.DrawWhere(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DRAGON));
            }) };
        }
    }
}
