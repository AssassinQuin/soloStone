using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// TTN_719t5（dbf 97635）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 1f6771f638df）。
    /// </summary>
    internal static class LeagueCard_TTN_719t5
    {
        [LeagueCard("TTN_719t5", 97635, Version = "1f6771f638df")]
        internal static void Configure(Card card)
        {
            // 火花机器人合并时把自身攻血和指定的额外效果交给右侧机械。
            Actions.MagneticRules.DeclareBonus(card, Actions.BonusEffects.Elusive);
        }
    }
}
