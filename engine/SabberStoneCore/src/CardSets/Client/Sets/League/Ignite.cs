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
    /// 点燃（SW_110，dbf 64434）：1 费法术。「造成$2点伤害。将一张伤害提高一点的「点燃」洗入
    /// 你的牌库。」伤害吃法强；洗入的下一张是同一个卡的新实体，其 TAG_SCRIPT_DATA_NUM_1 比本张
    /// 大 1，伤害就是 2 加这个数（照 Torch 的递增写法；洗入走 Generic.ShuffleIntoDeck，牌库满就丢）。
    /// </summary>
    internal static class Ignite
    {
        internal const int DbfId = 64434;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e5224d1e5127）。
        [LeagueCard("SW_110", 64434, Version = "e5224d1e5127")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                if (t != null)
                    new EffectContext(g, c.Id, s.Id, t.Id, k).Damage(t.Id, 2 + s[GameTag.TAG_SCRIPT_DATA_NUM_1], spellDamage: true);
                var next = Entity.FromCard(c, s.Card);
                next[GameTag.TAG_SCRIPT_DATA_NUM_1] = s[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                Generic.ShuffleIntoDeck(c, s, next);
            }) };
        }
    }
}
