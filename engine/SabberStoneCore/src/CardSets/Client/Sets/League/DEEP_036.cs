using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 塞拉赞恩（DEEP_036，dbf 104573）：7 费 7/5 的中立传说随从，元素。卡表文本「嘲讽。亡语：使你手牌和牌库中的所有元素牌属性值翻倍。」
    /// 规则出处（Hearthstone Wiki 的 Therazane 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Double the stats of all
    /// Elementals in your hand and deck.」；补丁记录里没有卡面改动；页面没有备注一节。嘲讽和元素在定义标签里。
    /// 手牌和牌库里的每张元素牌各挂一次大地母亲的恩泽（DEEP_036e，攻血翻倍的乘法附魔，ATK/HEALTH 的 MUL 写法照奇利亚斯的合成件）；
    /// 一张都没有就什么都不发生。翻倍挂在当时的实体上，之后再抽到的牌不翻。
    /// </summary>
    internal static class Therazane
    {
        internal const int DbfId = 104573;

        [LeagueCard("DEEP_036", DbfId, Version = "b069c3ff23a0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    foreach (IPlayable cardInHand in controller.HandZone.Where(p => p.Card.IsRace(Race.ELEMENTAL)).ToArray())
                        Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_036e"), (IPlayable)source, cardInHand);
                    foreach (IPlayable cardInDeck in controller.DeckZone.Where(p => p.Card.IsRace(Race.ELEMENTAL)).ToArray())
                        Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_036e"), (IPlayable)source, cardInDeck);
                })
            };
        }

        // 大地母亲的恩泽（DEEP_036e，dbf 104574）：「Doubled Attack and Health.」乘法数值附魔。
        [LeagueCard("DEEP_036e", 104574, Version = "bc34f3fdff00")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2), Health.Effect(EffectOperator.MUL, 2)) };
        }
    }
}
