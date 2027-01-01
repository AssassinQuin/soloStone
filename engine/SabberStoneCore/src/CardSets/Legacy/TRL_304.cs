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
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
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
	public partial class TrollCardsGen
	{
		private static void Define_TRL_304(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - PALADIN
			// [TRL_304] Farraki Battleaxe - COST:5 [ATK:3/HP:0]
			// - Set: troll, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Overkill:</b> Give a minion in your hand +2/+2.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 3
			// - OVERKILL = 1
			// --------------------------------------------------------
			cards.Add("TRL_304", new CardDef(new Power
			{
				OverkillTask = ComplexTask.BuffRandomMinion(EntityType.HAND, "TRL_304e")
			}));
		}
	}
}
