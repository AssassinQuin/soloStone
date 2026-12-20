using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 团队之灵（TOY_028，dbf 102381）：2 费 2/2（潜行随卡表）。「潜行一回合。
    /// 你的英雄在你的回合拥有+2攻击力。」
    /// 英雄的 +2 攻击是挂在团队之灵身上的英雄光环（AuraType.HERO）——她离场光环就散；
    /// 对手回合英雄本来就打不了人，所以不在光环里再按回合裁剪（唯一差别是对手回合英雄面板上
    /// 显示的攻击数，对局行为没有区别）。潜行的期限：我方下个回合开始时把 STEALTH 清掉
    /// （回合开始触发，只响一次）——它下场当回合有召唤失调打不了人，不会更早被攻击掉潜行。
    /// </summary>
    internal static class SpiritOfTheTeam
    {
        internal const int DbfId = 102381;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ef0afa9fcc44）。
        [LeagueCard("TOY_028", 102381, Version = "ef0afa9fcc44")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HERO, new Effect(GameTag.ATK, EffectOperator.ADD, 2)),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, k) => s[GameTag.STEALTH] = 0)
                }
            };
        }
    }
}
