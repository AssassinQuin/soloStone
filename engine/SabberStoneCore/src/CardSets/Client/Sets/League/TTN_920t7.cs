// 交换（TTN_920t7）单卡行为文件：1 费法术，两个随从互换属性（引擎单目标，另一个从其余随从里随机挑）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97692）；本体天才米米尔隆（TTN_920）随机获取它。
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>交换（TTN_920t7）：1 费法术，「选两个随从，互换属性」。引擎单目标：只指定一个，另一个从
    /// 两边的其余随从里随机挑（声明的近似）；互换用 SwapAttackHealthTask 的 SET 效果写法，历史附魔记
    /// Body Swap（TTN_920t7e；ScriptTag 不用：互换没有增量语义，只记事件）。</summary>
    internal static class MimironsSwitch
    {
        [LeagueCard("TTN_920t7", 97692, Version = "b247e5221f23")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(SwapStats) };
            // 目标需求（卡表行不导出 reqs）：限任意随从（字典与喇叭/倒带器共用，在 TTN_920.cs internal 共享）。
            card.SetPlayRequirements(MimirontheMastermind.AnyMinionTarget);
        }

        private static void SwapStats(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion primary)) return;
            var others = primary.Controller.BoardZone.Concat(primary.Controller.Opponent.BoardZone)
                .Where(m => m != primary && !m.ToBeDestroyed).ToArray();
            if (others.Length == 0) return;
            var partner = others[g.Random.Next(others.Length)];
            var source = (IPlayable)s;
            int aAtk = primary.AttackDamage, aHealth = primary.Health;
            int bAtk = partner.AttackDamage, bHealth = partner.Health;
            using (StatGainRules.Begin(primary, source, Cards.FromId("TTN_920t7e")))
            {
                ATK.Effect(EffectOperator.SET, bAtk).ApplyTo(primary);
                Health.Effect(EffectOperator.SET, bHealth).ApplyTo(primary);
            }
            using (StatGainRules.Begin(partner, source, Cards.FromId("TTN_920t7e")))
            {
                ATK.Effect(EffectOperator.SET, aAtk).ApplyTo(partner);
                Health.Effect(EffectOperator.SET, aHealth).ApplyTo(partner);
            }
            g.DeathProcessingAndAuraUpdate();
        }
    }
}
