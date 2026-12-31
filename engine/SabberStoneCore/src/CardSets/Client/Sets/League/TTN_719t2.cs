using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t2（dbf 97632）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 547d0c1957b9）。
    /// </summary>
    internal static class LeagueCard_TTN_719t2
    {
        [LeagueCard("TTN_719t2", 97632, Version = "547d0c1957b9")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Enums.GameTag.RUSH);
        }
    }
}
