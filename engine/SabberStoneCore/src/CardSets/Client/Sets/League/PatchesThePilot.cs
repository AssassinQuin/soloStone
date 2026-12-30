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
    internal static class PatchesThePilot
    {
        internal const int DbfId = 106620;
        internal const string ParachuteId = "VAC_933t";
        /// <summary>标识伞降咒符构造代币时读取的突袭模板。</summary>
        internal const string PirateId = "CAP_105t";

        /// <summary>登记飞行员帕奇斯洗入六张降落伞的战吼。</summary>
        [LeagueCard("VAC_933", 106620, Version = "cd737ed8db59")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 6; i++)
                    Generic.ShuffleIntoDeck(c, (IPlayable)s, Entity.FromCard(c, Cards.FromId(ParachuteId)));
            }) };
        }

        /// <summary>登记降落伞在抽牌时召唤冲锋海盗的效果。</summary>
        [LeagueCard("VAC_933t", 106621, Version = "56b3421c36c3")]
        internal static void ConfigureParachute(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { TopdeckTask = new SummonTask(FallingIllidari.Id) };
        }
    }
}
