using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血骑士领袖莉亚德琳（RLK_924）：「在你召唤攻击力低于本随从的随从后，使其获得圣盾和突袭。」
    /// 触发挂在 AFTER_SUMMON 上，来源是本方随从（MINIONS；它自己进场的召唤不算，引擎的规则）。召唤结算时比当时的
    /// 当前攻击力：被召唤者的攻击力严格小于它才触发。给场上的随从加上突袭时，引擎自己把它在本回合内可以攻击随从的
    /// 状态一并处理（和带突袭进场一样）。
    /// </summary>
    internal static class BloodMatriarchLiadrin
    {
        internal const int DbfId = 84740;

        private static readonly ApplyEffectTask ShieldAndRush = new ApplyEffectTask(EntityType.TARGET,
            new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1), Effects.Rush);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3aeb4858a7f9）。
        [LeagueCard("RLK_924", 84740, Version = "3aeb4858a7f9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((g, c, s, t, stack) => {
                        if (s is Minion me && t is Minion summoned && summoned.AttackDamage < me.AttackDamage)
                            ShieldAndRush.Process(g, c, s, t, stack);
                    })
                }
            };
        }
    }
}
