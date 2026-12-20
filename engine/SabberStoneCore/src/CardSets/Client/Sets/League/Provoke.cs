using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 挑衅（SW_023，dbf 64198）：0 费法术，可交易（交易走引擎的可交易规则，卡表带 TRADEABLE 标签）。
    /// 「选择一个友方随从。敌方随从攻击该随从。」结算时按战场顺序把能攻击的敌方随从
    /// （引擎的 Minion.CanAttack：醒着、没冻结、攻击力大于 0）逐个强制攻击这个目标，
    /// 每个攻击都走引擎现成的 AttackTask（写法同幽斑虎 BE_999 的强制攻击），攻击后死亡当场结算；
    /// 不能攻击的敌方随从（刚下场、被冻结）不攻击；目标中途死了，剩下的不再攻击。
    /// // 近似：引擎的强制攻击块不打掉攻击者的攻击次数（IsForced 的攻击不计攻击限制），
    /// 所以被强制攻击过的敌方随从本回合在引擎里仍算“未攻击过”；文本没有写这一层，伤害和反击都照常。
    /// </summary>
    internal static class Provoke
    {
        internal const int DbfId = 64198;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3130837290e8）。
        [LeagueCard("SW_023", 64198, Version = "3130837290e8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (!(t is Minion chosen) || chosen.Zone != c.BoardZone) return;
                foreach (var enemy in c.Opponent.BoardZone.Interactable.ToArray())
                {
                    if (chosen.Zone != c.BoardZone) break;      // 目标先死了：剩下的不再攻击
                    if (enemy.CanAttack)
                        new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, enemy, chosen, stack);
                }
            }) };
        }
    }
}
