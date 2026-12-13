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
    /// 铁匠锤（DED_527，dbf 64197）：4 费 5/1 的战士稀有武器，可交易。卡表文本「可交易 在你交易此牌后，获得+2耐久度。」
    /// <para>规则出处（Hearthstone Wiki 的 Blacksmithing Hammer 页，2026-12-13 下载原页读过；页面没有 Notes）：卡面
    /// 「Tradeable After you Trade this, gain +2 Durability.」；全标签 CLASS=10 RARITY=3 COST=4 CARDTYPE=7
    /// COLLECTIBLE=1 ATK=5 DECK_ACTION_COST=1 TRADEABLE=1 HEALTH=1；补丁记录只有「Patch 21.6.0.124497
    /// (2021-11-02): Added.」，没有改过。「在你交易此牌后」是引擎的交易后触发（Actions/TradeRules.cs，出处是
    /// Tradeable 页的备注：交易先抽替代牌、被交易的实体带着附魔回牌库的随机位置）：交易走完以后，被交易的实体跑
    /// 自己的任务，给自己挂上附魔 DED_527e——它这时在牌库里，+2 耐久跟着实体走（Tradeable 页备注「Unlike most
    /// moving between zones effects, the card does not lose any enchantments when traded.」），之后再抽到手里、
    /// 打出来是 5/3；没交易过的还是 5/1。交易抽到的替代牌即使是另一把铁匠锤，它不是被交易的那张，不加
    /// （TradeRules 的读法）。</para>
    /// </summary>
    internal static class BlacksmithingHammer
    {
        internal const string Enchant = "DED_527e";

        // 交易后的那一下：被交易的实体（这时在牌库里）给自己挂锻造。效果直接写在实体上，跟着它回手、上装备。
        private static readonly ISimpleTask Forge = new CustomTask((g, c, s, t, k) => {
            if (s is IPlayable self)
                Generic.AddEnchantmentBlock(g, Cards.FromId(Enchant), self, self);
        });

        [LeagueCard("DED_527", 64197, Version = "995150c58a7e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.AfterTradeTask = Forge;
        }

        // 锻造（DED_527e，dbf 80585）：附魔「+2耐久度。」（卡面「+2 Durability.」，dbf 80585，fp 57d2cdf4bfc3）。
        // 武器的耐久是 DURABILITY 标签（卡表行的 HEALTH=1 装载时复制成 DURABILITY，Loader/CardLoader），
        // +2 走效果系统（同海盗藏品 BT_124e 的写法）。
        [LeagueCard("DED_527e", 80585, Version = "57d2cdf4bfc3")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DURABILITY, EffectOperator.ADD, 2)) };
        }
    }
}
