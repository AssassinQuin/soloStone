using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血帆桨手（CS3_008，dbf 103098）：1 费 2/1 海盗。「战吼：你的下一张武器牌的法力值消耗减少（1）点。」
    /// 给自己挂一张附魔 CS3_008e（Generic.AddEnchantmentBlock，写法同深岩矿工布莱恩）：附魔带着一个手牌光环，
    /// 条件是这张手牌是武器（Aura.Condition 走 SelfCondition.IsWeapon，非武器不生效），把费用减 1；
    /// RemoveTrigger 钉在 PLAY_CARD 且打出的是武器上（SelfCondition.IsWeapon），打出武器的那一刻光环整个移除，
    /// 也就是“下一张武器”只吃这一次便宜。没打出武器前，它一直在（跨回合）。
    /// </summary>
    internal static class BloodsailDeckhand
    {
        internal const int DbfId = 103098;
        internal const int EnchantDbfId = 63159;
        internal const string EnchantId = "CS3_008e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c6305dd31d7c）。
        [LeagueCard("CS3_008", 103098, Version = "c6305dd31d7c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c)) };
        }

        // 衍生附魔：下一张武器牌费用减 1；自己一方打出武器时把附魔移除。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d6785df6a94a）。
        [LeagueCard("CS3_008e", 63159, Version = "d6785df6a94a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 1)) {
                    Condition = SelfCondition.IsWeapon
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    // FRIENDLY 限定是自己一方打出的武器，对方的武器不吃这个便宜。
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsWeapon,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
