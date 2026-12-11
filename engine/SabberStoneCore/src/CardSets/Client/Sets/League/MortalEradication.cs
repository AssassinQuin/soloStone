using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 凡人根除（TTN_460，dbf 97530）：「造成 $5 点伤害，随机分配到所有敌方随从身上。每消灭一个随从，
    /// 为你的英雄恢复 #2 点生命值。」分摊和十恶不赦同一个小块（5 点各成 1 发，每发之间结算死亡，
    /// 不吃法强——卡表带 ImmuneToSpellpower）；结算完数敌方随从少了几只，一只回 2 点。
    /// 「消灭」按被这一下打死的算（死亡的敌方随从），这里用结算前后的敌方随从数之差。
    /// </summary>
    internal static class MortalEradication
    {
        internal const int DbfId = 97530;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int before = c.Opponent.BoardZone.Count(m => m.Card.Type == CardType.MINION);
                SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                    deathProcessing: true).Process(g, c, s, t, k);
                int killed = before - c.Opponent.BoardZone.Count(m => m.Card.Type == CardType.MINION);
                if (killed > 0)
                    new EffectContext(g, c.Id, s.Id).Heal(c.Hero.Id, 2 * killed);
            }) };
        }
    }
}
