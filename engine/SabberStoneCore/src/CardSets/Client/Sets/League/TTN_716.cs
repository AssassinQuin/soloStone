// 烈焰猛兽（TTN_716）的战吼从对局随机池获取磁力机械，并在入手前减费。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class FlameBehemoth
    {
        [LeagueCard("TTN_716", 97593, Version = "24c94515143e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            var getMech = ComplexTask.Create(
                new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.MECHANICAL,
                    gameTagFilter: new[] { GameTag.MODULAR }),
                new ApplyEffectTask(EntityType.STACK, Effects.ReduceCost(2)),
                new AddStackTo(EntityType.HAND));
            card.Power = new Power { PowerTask = ComplexTask.Repeat(getMech, 2) };
        }
    }
}
