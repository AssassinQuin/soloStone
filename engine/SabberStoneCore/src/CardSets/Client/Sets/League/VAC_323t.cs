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
        [LeagueCard("VAC_323t", 108858, Version = "fb3cdaf57a33")]
        internal static void ConfigureNext(Card card) => Configure(card, "VAC_323t2");
    }
}
