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
    /// 盛装歌手（JAM_001，dbf 95336）：1 费随从。「在你的回合结束时，抽一张奥秘牌。」
    /// 回合结束触发（只算自己这回合），从牌库里抽第一张奥秘（实体上 SECRET == 1）；
    /// 牌库里没有奥秘就什么也不发生。
    /// </summary>
    internal static class CostumedSinger
    {
        internal const int DbfId = 95336;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 662c7e788097）。
        [LeagueCard("JAM_001", 95336, Version = "662c7e788097")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                    ctx.DrawWhere(p => p[GameTag.SECRET] == 1);
                })
            } };
        }
    }
}
