using System.Linq;
using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「抽牌库里符合条件的第一张牌」的共用办法（原初地下城历险家、砾岩旅伴、童话林地、投资良机）。
    /// 抽牌走 Generic.Draw（抽牌触发照发，手牌满就烧掉）；没有符合的牌什么都不抽，返回 null；
    /// 烧掉的也返回 null，调用方拿到非 null 的就是原路进手牌的那张原实体。
    /// </summary>
    internal static class LeagueDraw
    {
        internal static IPlayable First(Controller controller, Func<IPlayable, bool> filter)
        {
            var card = controller.DeckZone.FirstOrDefault(filter);
            if (card == null) return null;
            Generic.Draw(controller, card);
            return card.Zone == controller.HandZone ? card : null;
        }
    }
}
