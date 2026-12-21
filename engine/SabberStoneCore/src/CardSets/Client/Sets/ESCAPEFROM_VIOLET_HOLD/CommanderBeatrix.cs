using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CommanderBeatrix
    {
        [StandardCard("JAIL_397", 126621)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（构筑时选副牌的特殊卡不生成）。
        }
    }
}
