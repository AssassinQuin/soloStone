using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Agamaggan
    {
        [LeagueCard("EDR_489e1", 116678, StandardModule = true)]
        internal static void ConfigureGrant(Card card)
        {
            card.Implemented = true;
            // EDR_489e1 分期费用附魔：佩戴即记付款序号；e2 无此结算，按 id 分开声明。
            if (card.Id == "EDR_489e1") card.CostPaymentAtGrant = true;
            card.Power = new Power();
        }
    }
}
