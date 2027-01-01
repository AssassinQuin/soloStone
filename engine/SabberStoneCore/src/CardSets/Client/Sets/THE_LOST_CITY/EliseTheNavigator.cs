using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class EliseTheNavigator
    {
        private static bool IsEligible(IPlayable p) => CompositeLocationRules.Eligible(p.Controller);
 private static void Supported(Card card) { card.Implemented = true; }
        private static Card[] Bases(Game g, Controller c, IEntity s, TaskStack stack)
        {
            stack.Number = stack.Number1 = 0;
            return CompositeLocationRules.Eligible(c) ? new[] { Cards.FromId("TLC_100t1"), Cards.FromId("TLC_100t2"), Cards.FromId("TLC_100t3") } : Array.Empty<Card>();
        }
        private static void SaveBase(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => stack.Number = stack.Playables?.LastOrDefault()?.Id ?? 0;
        private static Card[] FirstAbilities(Game g, Controller c, IEntity s, TaskStack stack) => Abilities(g, stack, false);
        private static Card[] SecondAbilities(Game g, Controller c, IEntity s, TaskStack stack) => Abilities(g, stack, true);
        private static Card[] Abilities(Game g, TaskStack stack, bool second)
        {
            if (stack.Number == 0) return Array.Empty<Card>();
            string body = g.IdEntityDic[stack.Number].Card.Id;
            string excluded = second && stack.Number1 != 0 ? g.IdEntityDic[stack.Number1].Card.Id : null;
            return AssembleRules.Take(g, CompositeLocationRules.Components(body.Last() - '0')
                .Where(id => id != excluded).Select(Cards.FromId).ToList(), 3);
        }
        private static void SaveFirst(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => stack.Number1 = stack.Playables?.LastOrDefault()?.Id ?? 0;
        private static void Finish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var last = stack.Playables?.LastOrDefault();
            if (stack.Number == 0 || stack.Number1 == 0 || last == null) return;
            var definition = CompositeLocationRules.Compose(g.IdEntityDic[stack.Number].Card, g.IdEntityDic[stack.Number1].Card, last.Card);
            Generic.AddHandPhase(c, Entity.FromCard(c, definition, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id }));
        }
    }
}
namespace SabberStoneCore.CardSets.Client
{
    internal static class B18Autoplay2Pools
    {
        [OfflinePool("TLC_100", 117762)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("navigator-runic-spells", CompositeLocationRules.Spells,
                new[] { "DEATHKNIGHT", "DEMONHUNTER", "DRUID", "HUNTER", "MAGE", "PALADIN", "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR" }, destination: PoolDestination.Other)
        };
    }
}
