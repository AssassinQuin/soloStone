// 女祭司瓦丽丝琪（TSC_828，dbf 71945）：1 费 1/1 传说随从「战吼：在本回合每施放过一张法术，
// 就复原一个空法力水晶」。计数=控制者本回合已打出的法术张数（CardsPlayedThisTurn 里数
// CardType.SPELL——它是随从，不计自己）；复原=把本回合已用掉的水晶还回去（UsedMana 减回去，
// 只复原「空」的水晶，封顶在已用掉的数上，写法同 CATACLYSM/DarkscaleBroodmother 的还水晶）。
using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class PriestessValishj
    {
        internal const int DbfId = 71945;

        [LeagueCard("TSC_828", DbfId, Version = "5c749fa5c87d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                int spells = c.CardsPlayedThisTurn.Count(p => p.Type == CardType.SPELL);
                if (spells <= 0 || c.UsedMana <= 0) return;
                new SetControllerGameTagTask(GameTag.RESOURCES_USED, Math.Max(0, c.UsedMana - spells)).Process(g, c, s, t, stack);
            }) };
        }
    }
}
