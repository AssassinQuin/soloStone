using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「暗影法术」的判定，黑暗主教本尼迪塔斯、暗影布缝针、暮光欺诈者共用：法术派系标签（1635）是暗影（6）的法术。
    /// 派系编号取自卡表（引擎里没有带名字的派系枚举，上游脚本也写数字）。
    /// </summary>
    internal static class LeagueSpellSchool
    {
        internal const int Shadow = 6;
        // 自然（4）：原初地下城历险家的「如果是自然法术牌」用，编号同样取自卡表。
        internal const int Nature = 4;

        internal static bool IsShadow(IPlayable card) =>
            card.Card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == Shadow;
    }
}
