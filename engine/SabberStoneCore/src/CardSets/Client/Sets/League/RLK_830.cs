using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血肉巨兽（RLK_830，dbf 84692）：9 费 4/8 的中立稀有随从，亡灵。卡表文本「嘲讽。亡语：抽取另一张亡灵牌并召唤一个它的复制。」
    /// 规则出处（Hearthstone Wiki 的 Flesh Behemoth 页，2026-12-14 下载原页读过）：卡面「Taunt Deathrattle: Draw another Undead
    /// and summon a copy of it.」；补丁记录里没有卡面改动；页面没有备注一节。嘲讽和亡灵在定义标签里。
    /// 「另一张」从牌库里抽（EffectContext.DrawWhere 按种族=亡灵，没有符合的不抽、不吃疲劳）；抽到后召唤它的一个复制
    /// （按定义新建实体，落在它死掉的位置，SummonSide.DEATHRATTLE 的位置用 EffectContext.DeathrattlePosition）；
    /// 牌库里没有亡灵就不抽也不召唤。
    /// </summary>
    internal static class FleshBehemoth
    {
        internal const int DbfId = 84692;

        [LeagueCard("RLK_830", DbfId, Version = "1e9d438e6aae")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    IPlayable drawn = context.DrawWhere(p => p.Card.IsRace(Race.UNDEAD));
                    if (drawn == null) return;
                    context.Summon(drawn.Card, EffectContext.DeathrattlePosition(controller, source));
                })
            };
        }
    }
}
