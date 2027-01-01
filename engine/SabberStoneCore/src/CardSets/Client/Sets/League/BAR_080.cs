// 暗影猎手沃金（BAR_080，dbf 62176）：5 费 3/6 传说随从「战吼：选择一个随从。将其与随机一张牌互换」。
// wiki 页裁定（Hearthstone Wiki 的 Shadow Hunter Vol'jin 页 Notes）：随机池是被选随从所属玩家手里的随从
// （两边都可能被选）；如果它的主人手里没有别的随从，它就空手回主人手里。互换走 Generic 的正路：
// 回手 ReturnToHandBlock（离场光环/重置/回手事实），上场 SummonBlock（召唤触发），上在原来那个格子上。
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ShadowHunterVoljin
    {
        internal const int DbfId = 62176;

        [LeagueCard("BAR_080", DbfId, Version = "e9fffbaf6790")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (t is not Minion chosen) return;
                var owner = chosen.Controller;
                var pool = owner.HandZone.OfType<Minion>().ToArray();
                if (pool.Length == 0)
                {
                    // wiki Notes：主人手里没有别的随从，被选随从空手回主人手里、没有替换。
                    Generic.ReturnToHandBlock(owner, chosen);
                    return;
                }
                var incoming = pool[g.Random.Next(pool.Length)];
                int position = chosen.ZonePosition;
                if (Generic.ReturnToHandBlock(owner, chosen))
                {
                    // 被选中的手牌随从先摘出手牌区再召唤——SummonBlock 不做这一步，摘漏了它就同时挂在两个区。
                    owner.HandZone.Remove(incoming);
                    Generic.SummonBlock(g, incoming, position, s);
                }
            }) };
        }
    }
}
