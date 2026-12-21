using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 永世掠夺者（YOD_014，dbf 56089）：6 费 4/4 的牧师普通龙随从，卡表文本「战吼：对一个随从造成等同于其攻击力的伤害。」
    /// 目标任意随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）；伤害在结算时读目标当时的攻击力，走 EffectContext.Damage
    /// （随从战吼，不吃法术伤害）。
    /// </summary>
    internal static class EternalPredator
    {
        internal const int DbfId = 56089;

        [LeagueCard("YOD_014", DbfId, Version = "7c6bc888baef")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (t is Minion m)
                    new EffectContext(g, c.Id, s.Id, t.Id, k).Damage(t.Id, m.AttackDamage);
            }) };
        }
    }
}
