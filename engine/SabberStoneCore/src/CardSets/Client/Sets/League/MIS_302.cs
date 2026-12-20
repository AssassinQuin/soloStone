using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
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
    /// 买一冻一（MIS_302，dbf 108619）：3 费法术。「冻结一个随从，召唤一个它的被冻结的复制。」
    /// 目标打上冻结标签，复制照 BefuddledSummoner 的路子 Generic.Copy 到场上（保留随从状态），
    /// 复制再打上冻结标签。
    /// </summary>
    internal static class BuyOneGetOneFreeze
    {
        internal const int DbfId = 108619;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b56181e0d883）。
        [LeagueCard("MIS_302", 108619, Version = "b56181e0d883")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                if (!(t is Minion target) || target.Zone != target.Controller.BoardZone) return;
                target[GameTag.FROZEN] = 1;
                if (c.BoardZone.IsFull) return;
                var copy = (Minion)Generic.Copy(c, s, target, Zone.PLAY, preserveBoardMinionState: true);
                copy[GameTag.FROZEN] = 1;
            }) };
        }
    }
}
