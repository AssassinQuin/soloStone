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
		private static void Define_GIL_548(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [GIL_548] Book of Specters - COST:2
			// - Set: gilneas, Rarity: epic
			// --------------------------------------------------------
			// Text: Draw 3 cards. Discard any spells drawn.
			// --------------------------------------------------------
			cards.Add("GIL_548", new CardDef(new Power
			{
				//PowerTask = ComplexTask.Create(
				//	new DrawTask(true, 3),
				//	new FilterStackTask(SelfCondition.IsSpell),
				//	new DiscardTask(EntityType.STACK))
				PowerTask = new EnqueueTask(3, ComplexTask.Create(
					new DrawTask(true),
					new ConditionTask(EntityType.STACK, SelfCondition.IsSpell, SelfCondition.IsInZone(Zone.HAND)),
					new FlagTask(true, new DiscardTask(EntityType.STACK))))
			}));
		}
	}
}
