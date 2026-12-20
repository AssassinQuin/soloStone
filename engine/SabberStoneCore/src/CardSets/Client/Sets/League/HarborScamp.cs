using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 港口匪徒（SW_029，dbf 64277）：2 费 2/2。「战吼：抽一张海盗牌。」
    /// 用引擎现成的 EffectContext.DrawWhere 按种族（Card.Races 含 PIRATE）从牌库里挑一张抽上来，
    /// 牌库里没有海盗就不抽，也不吃疲劳。
    /// </summary>
    internal static class HarborScamp
    {
        internal const int DbfId = 64277;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8b4c9676c2fd）。
        [LeagueCard("SW_029", 64277, Version = "8b4c9676c2fd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(p => p.Card.IsRace(Race.PIRATE));
                return TaskState.COMPLETE;
            }) };
        }
    }
}
