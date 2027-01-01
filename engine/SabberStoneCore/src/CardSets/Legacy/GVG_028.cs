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
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GvgCardsGen
	{
		private static void Define_GVG_028(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [GVG_028] Trade Prince Gallywix - COST:6 [ATK:5/HP:8]
			// - Set: gvg, Rarity: legendary
			// --------------------------------------------------------
			// Text: Whenever your opponent casts a spell, gain a copy of it and give them a Coin.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("GVG_028", new CardDef(new Power
			{
				// Two independent triggers: a full hand on one side must not cancel the other half.
				// Gallywix's Coin "won't trigger Gallywix".
				Trigger = new MultiTrigger(
					new Trigger(TriggerType.CAST_SPELL)
					{
						TriggerSource = TriggerSource.ENEMY,
						Condition = new SelfCondition(me => me.Card.Id != "GVG_028t"),
						SingleTask = new CopyTask(EntityType.TARGET, Zone.HAND)
					},
					new Trigger(TriggerType.CAST_SPELL)
					{
						TriggerSource = TriggerSource.ENEMY,
						Condition = new SelfCondition(me => me.Card.Id != "GVG_028t"),
						SingleTask = new AddCardTo("GVG_028t", EntityType.OP_HAND)
					})
			}));
		}
	}
}
