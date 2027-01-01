// 飞行员帕奇斯将降落伞洗入牌库，抽牌结算降落伞时召唤冲锋海盗。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PatchesThePilot
    {

        /// <summary>登记降落伞在抽牌时召唤冲锋海盗的效果。</summary>
        [LeagueCard("VAC_933t", 106621, Version = "56b3421c36c3")]
        internal static void ConfigureParachute(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { TopdeckTask = new SummonTask(FallingIllidari.Id) };
        }
    }
}
