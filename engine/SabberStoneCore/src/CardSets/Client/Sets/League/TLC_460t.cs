// 源生之石（TLC_460t，dbf 118191）：3 费 0/8 武器，任务 禁忌序列（TLC_460，dbf 118183）的奖励
// （CardToHand 进手，奖励声明在 THE_LOST_CITY/TheForbiddenSequence.cs 的 QuestDefinition 上）。
// 「在你发现一张牌后，本武器会使用其余选项并失去 1 点耐久」住在机制文件 Actions/AutoPlayRules.cs：
// 未选项只存在于选择存活期间，发现完成的语义收口点（CaptureDiscover 冻结、ReserveDiscoverCharge 记耐久、
// DrainDiscover 经 AutoPlayRules.Play 打出）接手，AFTER_DISCOVER 触发够不到；本文件按基础定义登记（wild.json 无此行，无 Version）。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class OriginStone
    {
        [LeagueCard("TLC_460t", 118191)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
