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
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class Expert1CardsGen
	{
		private static void Define_EX1_323h(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- HERO - WARLOCK
			// [EX1_323h] Lord Jaraxxus (*) - COST:0 [ATK:0/HP:15]
			// - Race: demon, Fac: neutral, Set: expert1, Rarity: legendary
			// --------------------------------------------------------
			// GameTag:
			// - HERO_POWER = 1178
			// --------------------------------------------------------
			cards.Add("EX1_323h", new CardDef());
		}
	}
}
