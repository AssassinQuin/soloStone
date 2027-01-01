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

        /// <summary>登记飞行员帕奇斯洗入六张降落伞的战吼。</summary>
        [LeagueCard("VAC_933", 106620, Version = "07a7109879ad")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 6; i++)
                    Generic.ShuffleIntoDeck(c, (IPlayable)s, Entity.FromCard(c, Cards.FromId(ParachuteId)));
            }) };
        }
    }
}
