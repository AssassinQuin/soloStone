using System;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 湍流元素特布勒斯（WORK_013）：「猎人游客 战吼：使你手牌，牌库和战场上的所有其他战吼随从获得 +1/+1。」
    /// 三个区的随从逐个挂 +1/+1 附魔（照 BE 套 Vaultkeeper 的直接附魔写法，不需要附魔卡牌）；
    /// 手牌和牌库里的随从牌带着强化进场面（附魔跟着实体走）。
    /// </summary>
    internal static class Turbulus
    {
        internal const int DbfId = 110765;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f1d07d5a1b00）。
        [LeagueCard("WORK_013", 110765, Version = "f1d07d5a1b00")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var playable in c.HandZone.Concat(c.DeckZone))
                    if (playable.Card.Type == CardType.MINION && playable.Card[GameTag.BATTLECRY] == 1)
                        new Enchant(Effects.Attack_N(1), Effects.Health_N(1)).ActivateTo(playable);
                foreach (var minion in c.BoardZone.Interactable)
                    // 「其他」不含湍流元素特布勒斯自己：打出时它已经进场面（PlayCard 先入区后结算战吼），
                    // 它自己带战吼标签，不排除就会给自己也 +1/+1（照雪落守护者的写法）。
                    if (minion.Id != s.Id && minion.Card[GameTag.BATTLECRY] == 1)
                        new Enchant(Effects.Attack_N(1), Effects.Health_N(1)).ActivateTo(minion);
            }) };
        }
    }
}
