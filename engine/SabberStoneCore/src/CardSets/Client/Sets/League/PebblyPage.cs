using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 砾岩旅伴（WON_090）：「战吼：抽一张过载牌。在本回合中，你不会过载。」
    /// 抽牌走 LeagueDraw.First（牌库里的第一张过载牌）；「不会过载」给英雄挂砾岩荷载（WON_090e）附魔。
    /// 引擎里过载结晶在打牌的当下记进 OverloadOwed、下回合开始才转成 OverloadLocked 真正扣，
    /// 所以砾岩荷载在自己人的下回合开始（TURN_START）把 OverloadLocked 清零——这一刻晶体刚锁上、
    /// 还没被花掉，效果就是「这一回合打的过载牌这局从未过载」。
    /// </summary>
    internal static partial class PebblyPage
    {
        internal const int DbfId = 102632;
        internal const int EnchantDbfId = 102900;   // WON_090e「Pebbled」
        internal const string EnchantId = "WON_090e";
    }

    /// <summary>
    /// 砾岩荷载（WON_090e，砾岩旅伴的附魔）：挂上后在自己的下回合开始把锁着的过载结晶清零并自我移除。
    /// </summary>
    internal static partial class Pebbled
    {
        internal const int DbfId = 102900;
    }
}
