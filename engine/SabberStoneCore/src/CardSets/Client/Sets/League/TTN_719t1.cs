using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t1（dbf 97631）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 665c8ca4be24）。
    /// </summary>
    internal static class LeagueCard_TTN_719t1
    {
        [LeagueCard("TTN_719t1", 97631, Version = "097f53f869a2")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Enums.GameTag.TAUNT);
        }
    }
}
