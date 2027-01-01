// 大主教玛拉达尔（GDB_470）战吼把本回合下一张牌的支付方式改为残骸。
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ExarchMaladaar
    {
        [LeagueCard("GDB_470", 111682, Version = "0ea16aa79426")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, owner, source, target, stack) => {
                CostRules.AddNextCardRule(owner, CostPaymentKind.Corpses, expiryTurn: game.Turn);
            }) };
        }
    }
}
