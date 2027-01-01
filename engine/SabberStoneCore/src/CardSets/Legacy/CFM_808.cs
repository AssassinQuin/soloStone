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
	public partial class GangsCardsGen
	{
		private static void Define_CFM_808(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [CFM_808] Genzo, the Shark - COST:4 [ATK:5/HP:4]
			// - Set: gangs, Rarity: legendary
			// --------------------------------------------------------
			// Text: Whenever this attacks, both players draw until they have 3 cards.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("CFM_808", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.ATTACK)
				{
					TriggerSource = TriggerSource.SELF,
					SingleTask = ComplexTask.Create(new FuncNumberTask(p =>
						{
							Controller controller = p.Controller;
							int diffHands = 3 - controller.HandZone.Count;
							return diffHands > 0 ? diffHands : 0;
						}),
						new EnqueueNumberTask(new DrawTask()),
						new ClearStackTask(),
						ComplexTask.Create(new FuncNumberTask(p =>
							{
								Controller controller = p.Controller;
								int diffHands = 3 - controller.Opponent.HandZone.Count;
								return diffHands > 0 ? diffHands : 0;
							}),
							new EnqueueNumberTask(new DrawOpTask())))
				}
			}));
		}
	}
}
