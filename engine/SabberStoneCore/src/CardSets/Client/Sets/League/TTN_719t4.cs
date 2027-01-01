using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t4（dbf 97634）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 1a2420ad6717）。
    /// </summary>
    internal static class LeagueCard_TTN_719t4
    {
        [LeagueCard("TTN_719t4", 97634, Version = "83ee04c85ac1")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Enums.GameTag.POISONOUS);
        }
    }
}
