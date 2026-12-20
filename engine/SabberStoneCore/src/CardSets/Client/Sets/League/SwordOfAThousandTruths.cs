using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 锯齿符文剑（SW_075t）：15/3 的武器代币，由埃尔文野猪的亡语经 WeaponTask 装备；
    /// 不具备收藏性（facts 里 collectible 为空），也不进任何随机池。
    /// 「在你的英雄攻击之后，摧毁对手的法力水晶」：把对手剩下的法力全数摧毁——
    /// 没花的法力（临时法力在内）先走引擎自己的付费路径记成已花，再用
    /// ManaCrystalEmptyTask 把上限清到 0；之后对手的 BaseMana 和 RemainingMana 都是 0。
    /// 触发挂在装备者的英雄上（TriggerSource.HERO），WeaponTask 装备时激活、武器离开时移除。
    /// </summary>
    internal static class SwordOfAThousandTruths
    {
        internal const int DbfId = 64772;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 43f80d76cfd1）。
        [LeagueCard("SW_075t", 64772, Version = "43f80d76cfd1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = ComplexTask.Create(
                    // 对手没花的法力先记成已花（含临时法力），数目进栈；摧毁的就是剩下的全部。
                    new FuncNumberTask(source => {
                        var opponent = source.Controller.Opponent;
                        Generic.SpendMana(opponent, source, Math.Max(0, opponent.RemainingMana), HistoryPaymentKind.Other);
                        return -opponent.BaseMana;
                    }),
                    new ManaCrystalEmptyTask(0, opponent: true, useNumber: true))
            } };
        }
    }
}
