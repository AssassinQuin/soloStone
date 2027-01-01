using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Rebuke
    {

        [LeagueCard("GIL_203e", 49205, UsesLegacy = true)]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5)) {
                    Condition = new SelfCondition(p => p is Spell && OwnersTurn.Eval(p)),
                    RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn),
                    // 回合一换条件就要重估（Aura.Update 里的 RenewAll）：RenewAll 原本不认 OP_HAND，Aura.cs 补了这一分支。
                    Restless = true
                }
            };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	#region copyright
	// SabberStone, Hearthstone Simulator in C# .NET Core
	// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
	//
	// SabberStone is free software: you can redistribute it and/or modify
	// it under the terms of the GNU Affero General Public License as
	// published by the Free Software Foundation, either version 3 of the
	// License.
	// SabberStone is distributed in the hope that it will be useful,
	// but WITHOUT ANY WARRANTY; without even the implied warranty of
	// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	// GNU Affero General Public License for more details.
	#endregion

	using System;
	using System.Collections.Generic;
	using System.Linq;
	using SabberStoneCore.Actions;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Model.Zones;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class GilneasCardsGen
	{
		private static void Define_GIL_203e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [GIL_203e] Rebuked (*) - COST:0
			// - Set: gilneas,
			// --------------------------------------------------------
			// Text: Your spells cost (5) more this turn.
			// --------------------------------------------------------
			cards.Add("GIL_203e", new CardDef(new Power
			{
				Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5))
				{
					Condition = SelfCondition.IsSpell,
					RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn)
				}
			}));
		}
	}
}
