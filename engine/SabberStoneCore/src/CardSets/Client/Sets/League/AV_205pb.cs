using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WildheartGuff
    {

        // 山谷植根（AV_205pb，dbf 72840）：卡表文本「抽一张牌。」（「Draw a card.」），2 费法术，培育的另一个选项。
        [LeagueCard("AV_205pb", 72840, Version = "0dbcd9b72176")]
        internal static void ConfigureValleyRoot(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(1) };
        }
    }
}
