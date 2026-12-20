using System.Collections.Generic;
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
    /// 后台保镖（JAM_014，dbf 94821）：4 费 4/5 嘲讽（嘲讽随卡表）。
    /// 「战吼：变形一个友方随从，使其成为本随从的复制。」
    /// 目标照出牌要求限定友方随从；结算是把目标按引擎现成的变形块变成“本随从”这张卡的全新实体
    /// （Generic.ChangeEntity，目标身上的附魔一并清掉，和火变羊一个流程）。照卡牌维基的说法，
    /// 复制是后台保镖卡面的 4/5 嘲讽，不带走目标原来的加强；本随从身上若另有加强，
    /// 引擎的变形块也不复制（变形按卡面来），这里照卡面做。
    /// </summary>
    internal static class BackstageBouncer
    {
        internal const int DbfId = 94821;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 763a6b1da2a5）。
        [LeagueCard("JAM_014", 94821, Version = "763a6b1da2a5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (!(s is Minion) || !(t is Minion victim) || victim.Zone != c.BoardZone) return;
                Generic.ChangeEntity(c, victim, s.Card, true);
            }) };
        }
    }
}
