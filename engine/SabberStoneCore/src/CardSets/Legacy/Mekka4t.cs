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

#if NOSPAN
using SabberStoneCore.Model.Zones;
#else
using System;
#endif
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
	public partial class HofCardsGen
	{
		private static void Define_Mekka4t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [Mekka4t] Chicken (*) - COST:0 [ATK:1/HP:1]
			// - Race: beast, Set: hof,
			// --------------------------------------------------------
			// Text: <i>Hey Chicken!</i>
			// --------------------------------------------------------
			cards.Add("Mekka4t", new CardDef(new Power
			{
				// TODO [Mekka4t] Chicken && Test: Chicken_Mekka4t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
