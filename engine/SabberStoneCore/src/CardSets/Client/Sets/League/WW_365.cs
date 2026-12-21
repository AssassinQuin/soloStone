using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 不许乱动（WW_365，dbf 101142）：2 费圣骑士稀有神圣法术，可交易。卡表文本
    /// 「可交易 将一个随从的攻击力和生命值变为1。快枪：然后对其造成$1点伤害。」
    /// 目标任意随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）。先把附魔 WW_365e（1/1）挂到目标身上，快枪成立
    /// （KeywordRules.Quickdraw：这回合进的手牌且从手里打出）时再对其造成 1 点伤害（$ 数值，按 SpellDamageRules 加法伤）。
    /// </summary>
    internal static class HoldStill
    {
        internal const int DbfId = 101142;

        [LeagueCard("WW_365", DbfId, Version = "6596cd20e199")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new AddEnchantmentTask("WW_365e", EntityType.TARGET),
                    ComplexTask.Conditional(new SelfCondition(me => KeywordRules.Quickdraw(me)),
                        new CustomTask((g, c, s, t, k) =>
                            new DamageTask(SpellDamageRules.Amount((IPlayable)s, 1), EntityType.TARGET).Process(g, c, s, t, k))))
            };
        }
    }
}
