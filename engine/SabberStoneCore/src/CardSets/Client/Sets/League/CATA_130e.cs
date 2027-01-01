using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CrystalspineCub
    {
        [LeagueCard("CATA_130e",122980, StandardModule = true)]
        internal static void Buff(Card card)
        { card.Implemented=true;card.Power=new Power { Enchant=new Enchant(Effects.AttackHealth_N(1)) }; }
    }
}
