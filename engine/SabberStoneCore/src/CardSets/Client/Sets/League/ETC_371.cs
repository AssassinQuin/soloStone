using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 因扎（ETC_371，dbf 92338）：5 费 5/5 传说随从。
    /// 卡面文本「战吼：在本局对战的剩余时间内，你的过载牌法力值消耗减少（1）点。」。
    /// 规则出处（Hearthstone Wiki 的 Inzah 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现；卡面机制标签 Playerbound（效果随玩家，不随本体）与零售卡表里的附魔行
    /// ETC_371e1（dbf 102180，「For the rest of the game, your Overload cards cost (1) less.」）一致。
    /// 读法：挂一张玩家级持续附魔（Generic.AddEnchantmentBlock 挂在控制者身上，写法同深岩矿工布莱恩），
    /// 手牌费用光环 Aura(HAND) 条件 SelfCondition.IsOverloadCard（卡表行带 OVERLOAD 即算过载牌），
    /// 没有失效条件——本局一直减，本体死了也在（Playerbound）。光环挂在手牌：上场的瞬间就在手的所有
    /// 过载牌一起降价，之后进手的也一样（引擎手牌光环的既有口径）。
    /// 附魔 ETC_371e1 是运行时构造的定义（联赛 facts 没有这一行，行落地后换正规登记；REV_316 的先例）。
    /// </summary>
    internal static class Inzah
    {
        private const string EnchantId = "ETC_371e1";
        private const int EnchantDbfId = 102180;

        [LeagueCard("ETC_371", 92338, Version = "49dfca5bcf52")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, OverloadEnchant, (IPlayable)s, c)) };
        }

        // 持续附魔（ETC_371e1，dbf 102180）：你的过载牌费用减 1。
        private static Card _enchant;
        private static Card OverloadEnchant => _enchant ??= BuildEnchant();

        private static Card BuildEnchant()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Super Cool"),
                new Tag(GameTag.CARDTEXT, "For the rest of the game, your Overload cards cost (1) less."),
            };
            var card = new Card(EnchantId, EnchantDbfId, raw, new System.Collections.Generic.Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 1)) {
                    Condition = SelfCondition.IsOverloadCard
                }
            };
            card.Implemented = true;
            return card;
        }
    }
}
