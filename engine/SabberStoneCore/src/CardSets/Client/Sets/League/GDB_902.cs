using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 潜入（GDB_902，dbf 114513）：3 费恶魔猎手普通法术，没有法术学派。卡表文本「选择一个随从。对所有其他随从造成$3点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Infiltrate 页，2026-12-13 下载原页读过）：卡面「Choose a minion. Deal 3 damage to all other minions.」；
    /// 版本是补丁记录的最后一条「Patch 31.0.0.210009 (2024-10-29): Added.」。页面没有备注一节。
    /// 目标是任意一个随从（两边的都行）；结算时双方战场上除它以外的随从各受 3 点伤害，伤害吃法术强度（卡面文本的 $ 号）。
    /// 一次都打完，再结算死亡。引擎的目标类型里没有「除目标外的所有随从」（ENEMIES_NOTARGET 只管敌方），所以按战场共用的
    /// Interactable 逐个结算。
    /// </summary>
    internal static class Infiltrate
    {
        [LeagueCard("GDB_902", 114513, Version = "23fbae36f948")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    foreach (var minion in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable))
                        if (!ReferenceEquals(minion, t))
                            new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, minion, k);
                })
            };
        }
    }
}
