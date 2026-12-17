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
    /// <summary>
    /// 玩具故障（MIS_107，dbf 105573）：2 费的法师法术，奥术派系。
    /// 「造成$3点伤害，随机分配到所有敌方随从身上。如果你的牌库中没有随从牌，再造成$3点。」
    /// 规则出处（Hearthstone Wiki 的 Malfunction 页，2026-12-15 下载原页读过）：卡面如上；页面没有备注一节，
    /// 补丁记录只有 29.4 加入。派系是奥术（SPELL_SCHOOL 1），没有 ImmuneToSpellpower 标签：$3 吃法术伤害
    /// （SpellDamageRules.Amount 在结算时加上总量），两段都是 $3，各按当时的法术伤害加一遍。
    /// 「随机分配」照奥术飞弹一族（EX1_277）：SplitHits.Inline 发 N 枚、每枚 ComplexTask.DamageRandomTargets
    /// 打一个随机敌方随从 1 点（死亡结算留在技能序列之外，deathProcessing: false，死了的不再中弹）；
    /// 只分给敌方随从（OP_MINIONS），英雄不在内；场上没有敌方随从就什么都不打。
    /// 「牌库里没有随从牌」在第二段结算前看 DeckZone：没有 MINION 就再发同样的一段。
    /// </summary>
    internal static class Malfunction
    {
        internal const int DbfId = 105573;

        private static readonly ISimpleTask Blast = new CustomTask((g, c, s, t, k) => {
            int amount = SpellDamageRules.Amount((IPlayable)s, 3);
            SplitHits.Inline(g, c, s, amount, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                deathProcessing: false);
            if (!c.DeckZone.Any(p => p.Card.Type == CardType.MINION))
                SplitHits.Inline(g, c, s, amount, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                    deathProcessing: false);
        });

        [LeagueCard("MIS_107", DbfId, Version = "6f0cd868be37")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = Blast };
        }
    }
}
