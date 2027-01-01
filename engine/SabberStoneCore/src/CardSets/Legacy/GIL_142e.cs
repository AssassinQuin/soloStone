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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class GilneasCardsGen
	{
		private static void Define_GIL_142e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [GIL_142e] Shifting (*) - COST:0
			// - Set: gilneas,
			// --------------------------------------------------------
			// Text: Transforming into random card from your opponent's hand.
			// --------------------------------------------------------
			cards.Add("GIL_142e", new CardDef(new Power
			{
				Enchant = new Enchant(GameTag.SHIFTING, EffectOperator.SET, 1)
				{
					RemoveWhenPlayed = true
				},
				Trigger = new Trigger(TriggerType.TURN_START)
				{
					FastExecution = true,
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.SOURCE),
						new IncludeTask(EntityType.TARGET, addFlag: true),
						new FuncPlayablesTask(list =>
						{
							IPlayable p = list[1];

							if (p.Zone != p.Controller.HandZone)
								return null;

							Card pick = p.Controller.Opponent.HandZone.Random?.Card;
							if (pick == null) return null;
							IPlayable result = Generic.ChangeEntityBlock.Invoke(p.Controller, p, pick, true);
							Generic.AddEnchantmentBlock(p.Game, Cards.FromId("GIL_142e"), list[0], result, 0, 0, 0);
							return null;
						}))
				}
			}));
		}
	}
}
