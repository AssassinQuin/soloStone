using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑石摇滚（ETC_417，dbf 90678）：5 费法术。「使你牌库中的所有随从牌获得等同于其法力值消耗的攻击力和生命值。」
    /// 结算时把牌库里的每张随从牌直接加上它卡面费用的攻击力和生命值（攻击和生命写在牌的标签上，
    /// 写法同卡牌代码里直接给随从定属性的先例），再挂一张没有效果的附魔 ETC_417e 当记账
    /// （证明它被这张法术加过；附魔不带效果，走脚本数值的 Enchant 通道对牌库里的牌没生效，见 proof 的经过）。
    /// 0 费的随从等于没加。牌库里没有随从就什么都不发生。加在牌库里的随从身上，抽上来、打出去都带着。
    /// </summary>
    internal static class BlackrockNRoll
    {
        internal const int DbfId = 90678;
        internal const int EnchantDbfId = 94247;
        internal const string EnchantId = "ETC_417e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4bf4e4645b9a）。
        [LeagueCard("ETC_417", 90678, Version = "4bf4e4645b9a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (var minion in c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                {
                    int cost = minion.Card.Cost;
                    minion[GameTag.ATK] += cost;
                    minion[GameTag.HEALTH] += cost;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, minion);
                }
            }) };
        }

        // 衍生附魔：只当记账用，没有效果（AddEnchantmentBlock 要求 Power 至少是个空对象）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1eaafb339042）。
        [LeagueCard("ETC_417e", 94247, Version = "1eaafb339042")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
