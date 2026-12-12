using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 热浪来袭（WW_377，dbf 101462）：2 费法师法术。「造成2点伤害，命中一个敌方随从及其相邻随从。快速射击：改为命中所有敌人。」
    /// 快速射击走 Actions/KeywordRules：这张牌是这回合进的手牌并且是从手牌打出的，就对所有敌人（随从和英雄）各 2 点；
    /// 否则对目标及其相邻随从各 2 点（相邻随从是目标所在一侧的左右两格，同漏斗蛋糕 FunnelCake）。
    /// 目标照真实卡面：快速射击时不出箭头（KeywordRules.QuickdrawReplacesTarget），不是快速射击时和普通的可选目标一样。
    /// </summary>
    internal static class HeatWave
    {
        [LeagueCard("WW_377", 101462, Version = "38c3517e038a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            KeywordRules.QuickdrawReplacesTarget(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                if (KeywordRules.Quickdraw((IPlayable)s))
                {
                    ctx.DamageBatch(c.Opponent.BoardZone.Select(m => m.Id).Concat(new[] { c.Opponent.Hero.Id }), 2, true);
                    return;
                }
                if (t is Minion chosen && chosen.Zone == chosen.Controller.BoardZone)
                    ctx.DamageBatch(new[] { chosen }.Concat(chosen.GetAdjacentMinions()).Select(m => m.Id), 2, true);
            }) };
        }
    }
}
