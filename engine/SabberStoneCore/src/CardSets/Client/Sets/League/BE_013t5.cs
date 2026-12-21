using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无面狂热者（BE_013t5，dbf 132349）：克苏恩的仆从（BE_013t4）召出来的 2/2 嘲讽 token，登记从
    /// BE/BECards.cs 的 register 行转来（一张卡一份登记；原行挂在 CthunAbilities.Configure 上，只设 Implemented）。
    /// 数值以卡表为准：cards.en.json / cards.zh.json 的行都是攻 2 血 2，实战记录也一样——
    /// 记录真相：game-2026_12_19_10_50_36-01 第 22 步（0 基 21）两只狂热者进场即 2/2、
    /// game-2026_12_18_20_40_04-02 第 31 步（0 基 29）t4 之后 2/2。基文件的旧行写的血 3，由基文件刷新
    /// （tools/gen_league_facts.py --refresh-base）写成卡表值（fp 6265d3d21d54，[45,2]），引擎里只有这一份定义。
    /// </summary>
    internal static class FacelessFanatic
    {
        internal const int DbfId = 132349;

        [LeagueCard("BE_013t5", DbfId, Version = "6265d3d21d54")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
