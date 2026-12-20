using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 深岩矿工布莱恩（DEEP_020）：「战吼：如果你的套牌里没有相同的牌，则在本局对战的剩余时间内，你的战吼会触发两次。」
    /// 「套牌里没有相同的牌」看的是开局那副牌表（Controller.DeckCards，开局后不变），不是结算时牌库里剩下的牌：
    /// 两张牌的卡牌身份（Card.Identity）相同就是“相同的牌”，同引擎的高地条件 SelfCondition.IsNoDupeInDeck 一个比法。
    /// 满足时给玩家挂一张附魔 DEEP_020e（Generic.AddEnchantmentBlock，目标是自己）：附魔带着一个玩家光环，
    /// 把 EXTRA_BATTLECRIES_BASE 设成 1，和铜须布莱恩自己的光环是同一个标签，引擎的出牌流程照常多结算一次战吼。
    /// 附魔挂在玩家身上，不随布莱恩离场而消失，所以是“本局对战的剩余时间内”。
    /// </summary>
    internal static class DeepminerBrann
    {
        internal const int DbfId = 104528;
        internal const int EnchantDbfId = 104529;
        internal const string EnchantId = "DEEP_020e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 81117ea66a1a）。
        [LeagueCard("DEEP_020", 104528, Version = "81117ea66a1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (DeckStartedWithNoDuplicates(c))
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c);
            }) };
        }

        // 衍生附魔：你的战吼会触发两次。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ffa1586fa9f9）。
        [LeagueCard("DEEP_020e", 104529, Version = "ffa1586fa9f9")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
            };
        }

        private static bool DeckStartedWithNoDuplicates(Controller controller) => DeckbuildingRules.StartedWithNoDuplicates(controller);
    }
}
