using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 洛瑟玛·塞隆（RLK_593，dbf 86383）：7 费 7/7 的中立传说随从。
    /// 「战吼：使你牌库中所有随从牌的属性值翻倍。」
    /// 规则出处（Hearthstone Wiki 的 Lor'themar Theron 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现；页面机制标签有 Multiply attack / Multiply health，照塞拉赞恩（DEEP_036）的写法：
    /// 牌库里的每张随从牌各挂一次精英战术（RLK_593e，dbf 86384，攻血 MUL 2 的乘法附魔，写法同
    /// 大地母亲的恩泽 DEEP_036e）。翻倍挂在当时的实体上，之后再抽到的牌不翻（已经翻过的抽上来还是翻的）；
    /// 非随从牌不动；牌库里没有随从牌就什么都不发生。
    /// </summary>
    internal static class LorthemarTheron
    {
        internal const int DbfId = 86383;
        internal const int EnchantDbfId = 86384;    // RLK_593e
        private const string EnchantId = "RLK_593e";

        [LeagueCard("RLK_593", DbfId, Version = "d03361978da4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                foreach (IPlayable cardInDeck in controller.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, cardInDeck);
            }) };
        }

        // 精英战术（RLK_593e，dbf 86384）：「Doubled Attack and Health.」攻血翻倍的乘法数值附魔。
        // 卡表行和大地母亲的恩泽（DEEP_036e）完全同文，指纹相同（bc34f3fdff00）。
        [LeagueCard(EnchantId, EnchantDbfId, Version = "bc34f3fdff00")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2), Health.Effect(EffectOperator.MUL, 2)) };
        }
    }
}
