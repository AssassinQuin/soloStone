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
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class UngoroCardsGen
	{
		private static void Define_UNG_101(Dictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [UNG_101] Shellshifter - COST:4 [ATK:3/HP:3]
			// - Set: ungoro, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Choose One - </b>Transform
			//       into a 5/3 with <b>Stealth</b>;
			//       or a 3/5 with <b>Taunt</b>.
			// --------------------------------------------------------
			// GameTag:
			// - CHOOSE_ONE = 1
			// --------------------------------------------------------
			// RefTag:
			// - TAUNT = 1
			// - STEALTH = 1
			// --------------------------------------------------------
			cards.Add("UNG_101", new CardDef(new Power
			{
				// CHOOSE_ONE, Choose Both option
				PowerTask = new TransformTask("UNG_101t3", EntityType.SOURCE)
			}));
		}
	}
}
