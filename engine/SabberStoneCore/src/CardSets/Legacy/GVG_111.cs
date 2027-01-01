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
		private static void Define_GVG_111(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [GVG_111] Mimiron's Head - COST:5 [ATK:4/HP:5]
			// - Race: mechanical, Set: gvg, Rarity: legendary
			// --------------------------------------------------------
			// Text: At the start of your turn, if you have at least 3 Mechs, destroy them all and form V-07-TR-0N.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("GVG_111", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.TURN_START)
				{
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.MINIONS),
						new FilterStackTask(SelfCondition.IsRace(Race.MECHANICAL)),
						new CountTask(EntityType.STACK),
						new NumberConditionTask(3, RelaSign.GEQ),
						new FlagTask(true, ComplexTask.Create(
							new IncludeTask(EntityType.MINIONS),
							new FilterStackTask(SelfCondition.IsRace(Race.MECHANICAL)),
							new DestroyTask(EntityType.STACK, true),
							new SummonTask("GVG_111t"))))
				}
			}));
		}
	}
}
