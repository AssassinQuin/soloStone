using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 装饰美术家（TOY_882）：「战吼：抽一张圣盾随从牌和一张光环牌。」
    /// 两次抽牌都走 EffectContext.DrawWhere（各自从牌库里随机抽一张符合条件的原实体，没有符合条件的就那一张不抽）。
    /// 「圣盾随从」是带圣盾关键字的随从牌（卡表的 DIVINE_SHIELD），「光环牌」是带光环标签的牌（卡表的 AURA）。
    /// 第二次抽牌在第一次之后，所以两次抽到的是不同的两张。
    /// </summary>
    internal static class TrinketArtist
    {
        internal const int DbfId = 104870;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 257c7469f100）。
        [LeagueCard("TOY_882", 104870, Version = "257c7469f100")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(p => p is Minion && p.Card[GameTag.DIVINE_SHIELD] == 1);
                ctx.DrawWhere(p => p.Card[GameTag.AURA] == 1);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
