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
		private static void Define_GVG_017(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [GVG_017] Call Pet - COST:2
			// - Set: gvg, Rarity: rare
			// --------------------------------------------------------
			// Text: Draw a card.
			//       If it's a Beast, it costs (4) less.
			// --------------------------------------------------------
			cards.Add("GVG_017", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new DrawTask(true),
					new FilterStackTask(SelfCondition.IsRace(Race.BEAST)),
					new AddAuraEffect(Effects.ReduceCost(4), EntityType.STACK))
			}));
		}
	}
}
