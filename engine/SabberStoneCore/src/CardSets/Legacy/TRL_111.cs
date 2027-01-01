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
		private static void Define_TRL_111(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- WEAPON - HUNTER
			// [TRL_111] Headhunter's Hatchet - COST:2 [ATK:2/HP:0]
			// - Set: troll, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If you
			//       control a Beast, gain
			//       +1 Durability.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 2
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("TRL_111", new CardDef(new Power
			{
				PowerTask = ComplexTask.Conditional(LegacyPoweredUpRules.Beast,
					new AddEnchantmentTask("TRL_111e1", EntityType.SOURCE))
			}));
		}
	}
}
