using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BoombossThogrun
    {

        // 衍生法术 TNT炸药：抽到时施放。随机摧毁你的手牌，牌库和战场上的各一张牌（TNT炸药除外）。
        [LeagueCard("WW_372t", 102028, Version = "08e95b578a49")]
        internal static void ConfigureTnt(Card card)
        {
            card.Implemented = true;
            // 卡表的精简版没带“抽到时施放”这个机制标签，文本里写着；补上，抽到时才算一次“抽到时施放”的施放。
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;
            card.Power = new Power { TopdeckTask = new CustomTask(BlowUp) };
        }
    }
}
