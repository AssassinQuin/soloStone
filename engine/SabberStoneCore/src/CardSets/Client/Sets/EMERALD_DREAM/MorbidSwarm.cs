using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MorbidSwarm
    {
        private static bool HasDamageBranch(Controller owner) => CorpseRules.CanSpend(owner, 2)
            && Cards.FromId("EDR_813b").GetValidPlayTargets(owner).Count > 0;
        private static bool CanFundDamage(IPlayable source) => HasDamageBranch(source.Controller);
    }
}
