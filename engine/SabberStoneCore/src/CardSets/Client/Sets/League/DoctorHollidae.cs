using SabberStoneCore.Enchants;
using System;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 荷利戴医生（WW_010）：「战吼：如果你的套牌里没有相同的牌，装备九蛙魔杖。」
    /// 「开局没有相同的牌」看 Controller.DeckCards（开局装进去的那副牌表），不看现在牌库里剩下的。
    /// 九蛙魔杖（WW_010t）是武器衍生物，装备走 WeaponTask。
    /// </summary>
    internal static class DoctorHollidae
    {
        internal const int DbfId = 99961;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2429a1dae416）。
        [LeagueCard("WW_010", 99961, Version = "2429a1dae416")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                bool duplicates = c.DeckCards.GroupBy(cardId => cardId.Id, StringComparer.Ordinal)
                    .Any(group => group.Count() > 1);
                if (duplicates) return;
                new WeaponTask("WW_010t").Process(g, c, s, t, stack);
            }) };
        }
    }
}
