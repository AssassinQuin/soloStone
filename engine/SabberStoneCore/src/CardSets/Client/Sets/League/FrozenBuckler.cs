using System;
using SabberStoneCore.Actions;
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
    /// 凝冰护盾（AV_109，dbf 67194）：2 费法术。「获得10点护甲值。在你的下个回合开始时，失去5点护甲值。」
    /// 施放时先得 10 点护甲（ArmorTask），再照冰血要塞的写法把本卡当计时附魔挂到自己身上
    /// （Generic.AddEnchantmentBlock）：附魔带着一个回合开始触发（默认只在自己回合开始时结算），
    /// 结算时最多掉 5 点护甲（护甲不足 5 就掉到 0，不为负），然后 RemoveAfterTriggered 把触发移除，
    /// 也就是只在自己“下个回合”开始时掉一次。掉护甲用负数的 ArmorTask，护甲不足以扣完就不扣成负数。
    /// </summary>
    internal static class FrozenBuckler
    {
        internal const int DbfId = 67194;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b22c57fce9f8）。
        [LeagueCard("AV_109", 67194, Version = "b22c57fce9f8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = Install,
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.ALL,
                    FastExecution = true,
                    RemoveAfterTriggered = true,
                    SingleTask = Lose
                }
            };
        }

        private static readonly ISimpleTask Install = new CustomTask((g, c, s, t, stack) => {
            new ArmorTask(10).Process(g, c, s, null, stack);
            Generic.AddEnchantmentBlock(g, s.Card, (IPlayable)s, c);
        });

        // 掉护甲只掉一次：施放时法术实体和附魔实体各带一份触发，用附魔上的记号钉住“只此一次”。
        private static readonly ISimpleTask Lose = new CustomTask((g, c, s, t, stack) => {
            if (!(s is Enchantment timer) || timer[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return;
            timer[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
            int loss = Math.Min(5, c.Hero.Armor);
            if (loss <= 0) return;
            new ArmorTask(-loss).Process(g, c, s, null, stack);
        });
    }
}
