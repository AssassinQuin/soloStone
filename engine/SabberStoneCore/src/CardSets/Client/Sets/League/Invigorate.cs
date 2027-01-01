using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鼓舞（WON_014）：「抉择：获得一个空的法力水晶；或者抽一张牌。」
    /// 抉择的两个选项是衍生法术 WON_014s（水晶）和 WON_014s2（抽牌），编号是卡表里的；
    /// 引擎的约定是 &lt;ID&gt;a、&lt;ID&gt;b，卡表里没有这两个编号，所以这张牌在自己的 Configure 里声明实际的选项牌。
    /// 效果写在选项牌上，打出时由引擎的抉择分派。
    /// </summary>
    internal static partial class Invigorate
    {
        internal const int DbfId = 102537;
    }
}
