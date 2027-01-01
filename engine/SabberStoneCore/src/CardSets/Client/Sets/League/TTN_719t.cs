using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t（dbf 97630）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 9d8c9c5bfdf6）。
    /// </summary>
    internal static class LeagueCard_TTN_719t
    {
        [LeagueCard("TTN_719t", 97630, Version = "a219c4e83e31")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Enums.GameTag.DIVINE_SHIELD);
        }
    }
}
