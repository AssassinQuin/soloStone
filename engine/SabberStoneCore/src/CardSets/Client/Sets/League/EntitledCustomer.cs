using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 资深顾客（SW_089，dbf 64898）：「战吼：对所有其他随从造成等同于你手牌数量的伤害。」
    /// 「所有其他」包括双方的随从（不含顾客自己，不含英雄），手牌数在结算时数；
    /// 伤害量不带 $ 记号，不吃法强。随从用引擎的共用战场口径（Interactable）。
    /// </summary>
    internal static class EntitledCustomer
    {
        internal const int DbfId = 64898;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 689e268dcf8f）。
        [LeagueCard("SW_089", 64898, Version = "689e268dcf8f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int damage = c.HandZone.Count;
                var context = new EffectContext(g, c.Id, s.Id);
                foreach (var minion in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable))
                    if (minion.Id != s.Id) context.Damage(minion.Id, damage);
            }) };
        }
    }
}
