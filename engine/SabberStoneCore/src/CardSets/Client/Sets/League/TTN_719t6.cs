using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t6（dbf 97636）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 8444e9ce9b5a）。
    /// </summary>
    internal static class LeagueCard_TTN_719t6
    {
        [LeagueCard("TTN_719t6", 97636, Version = "8444e9ce9b5a")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Enums.GameTag.REBORN);
        }
    }
}
