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
		private static void Define_CFM_717(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - SHAMAN
			// [CFM_717] Jade Claws - COST:2 [ATK:2/HP:0]
			// - Set: gangs, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Summon a{1} {0} <b>Jade Golem</b>.
			//       <b><b>Overload</b>:</b> (1)@<b>Battlecry:</b> Summon a <b>Jade Golem</b>.
			//       <b><b>Overload</b>:</b> (1)
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - OVERLOAD = 1
			// - BATTLECRY = 1
			// - OVERLOAD_OWED = 1
			// --------------------------------------------------------
			// RefTag:
			// - JADE_GOLEM = 1
			// --------------------------------------------------------
			cards.Add("CFM_717", new CardDef(new Power
			{
				PowerTask = ComplexTask.SummonJadeGolem(SummonSide.DEFAULT)
			}));
		}
	}
}
