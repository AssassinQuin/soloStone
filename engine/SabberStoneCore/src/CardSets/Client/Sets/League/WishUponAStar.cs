using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星空祈愿（TOY_877）：「使你手牌，牌库和战场上的所有随从获得 +2/+3。」
    /// 三个区的随从逐个挂 +2/+3 附魔（照 Vaultkeeper 的直接附魔写法），手牌和牌库里的随从牌
    /// 带着强化进场面。
    /// </summary>
    internal static class WishUponAStar
    {
        internal const int DbfId = 105473;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 71bf1def0562）。
        [LeagueCard("TOY_877", 105473, Version = "71bf1def0562")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var playable in c.HandZone.Concat(c.DeckZone))
                    if (playable.Card.Type == CardType.MINION)
                        new Enchant(Effects.Attack_N(2), Effects.Health_N(3)).ActivateTo(playable);
                foreach (var minion in c.BoardZone.Interactable)
                    new Enchant(Effects.Attack_N(2), Effects.Health_N(3)).ActivateTo(minion);
            }) };
        }
    }
}
