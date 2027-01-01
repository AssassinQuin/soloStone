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
    internal static partial class BloodsailDeckhand
    {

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
