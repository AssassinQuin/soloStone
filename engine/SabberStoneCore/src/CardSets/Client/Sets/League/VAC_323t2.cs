// 麦芽岩浆（VAC_323/t/t2）单卡行为文件：三杯饮料，打完下一杯进手牌。
// 挂钩点：LeagueCardAttribute 自动登记；伤害段与补杯段都在本文件的共享配方里。
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MaltedMagma
    {
        [LeagueCard("VAC_323t2", 108859, Version = "1498f76a5c7c")]
        internal static void ConfigureLast(Card card) => Configure(card, null);
    }
}
