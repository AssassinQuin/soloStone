using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 獠牙锥刃（BAR_330，dbf 63229）：1/2 武器。「亡语：抽一张亡语随从牌。」
    /// 亡语块按条件抽牌：牌库里的亡语随从（类型随从、带 DEATHRATTLE 标签）抽一张，
    /// 牌库里没有就不抽、也不吃疲劳。
    /// </summary>
    internal static class Tuskpiercer
    {
        internal const int DbfId = 63229;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b66957ecf703）。
        [LeagueCard("BAR_330", 63229, Version = "b66957ecf703")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(p => p.Card.Type == CardType.MINION && p.Card[GameTag.DEATHRATTLE] != 0);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
