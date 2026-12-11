using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「摧毁牌库顶 N 张牌」的共用小块。牌库顶是 DeckZone 的末尾（抽牌从那里抽）；走
    /// DestroyCardBlock：进墓地并当场触发它「被销毁」的效果。牌库剩不到 N 张就毁剩下的。
    /// </summary>
    internal static class LeagueDeckTop
    {
        internal static void DestroyTopOfDeck(Controller player, int count)
        {
            for (int i = 0; i < count && player.DeckZone.Count > 0; i++)
                Generic.DestroyCardBlock(player, player.DeckZone[player.DeckZone.Count - 1]);
        }
    }
}
