using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 破碎映像（DEEP_025）：「选择一个随从，将一个它的复制置入你的手牌，牌库和战场。」
    /// 三个复本都走引擎的 Generic.Copy，次序照文本：先进手牌（手牌满照抽牌的规矩烧掉），
    /// 再洗进牌库（牌库满就进不去），最后召唤到战场（战场满就不召唤）。手牌和牌库里的复本不带附魔
    /// （往回走的复制丢附魔，引擎自己的规矩）；战场上的那个是场上到场上的复制，带着目标身上的附魔。
    /// </summary>
    internal static class ShatteredReflections
    {
        internal const int DbfId = 102423;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8774d64f3396）。
        [LeagueCard("DEEP_025", 102423, Version = "8774d64f3396")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    if (!(t is Minion minion) || minion.Zone != minion.Controller.BoardZone) return;
                    Generic.Copy(c, s, minion, Zone.HAND);
                    Generic.Copy(c, s, minion, Zone.DECK);
                    if (!c.BoardZone.IsFull) Generic.Copy(c, s, minion, Zone.PLAY);
                })
            };
        }
    }
}
