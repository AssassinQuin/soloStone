using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// JAM_034e（dbf 95406）：从旧式 lambda 登记转标准单卡文件（行为原样，指纹钉 333ee1b69fd0）。
    /// </summary>
    internal static class LeagueCard_JAM_034e
    {
        [LeagueCard("JAM_034e", 95406, Version = "333ee1b69fd0")]
        internal static void Configure(Card card)
        {
            EnemySpellTax.ConfigureTax(card, 2);
        }
    }
}
