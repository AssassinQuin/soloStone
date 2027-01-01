using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DrumCircle
    {
        [LeagueCard("ETC_373b", 97383, StandardModule = true)]
        internal static void Buff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                foreach (var minion in c.BoardZone.GetAll()) {
                    Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_373be"), (IPlayable)s, minion);
                    Effects.TauntEff.ApplyTo(minion);
                }
            }) };
        }
    }
}
