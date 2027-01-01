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
		private static void Define_TRL_316(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [TRL_316] Jan'alai, the Dragonhawk - COST:7 [ATK:4/HP:4]
			// - Race: beast, Set: troll, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> If your Hero Power
			//       dealt 8 damage this game,
			//       summon Ragnaros the
			//       Firelord.@ <i>({0} left!)</i>@ <i>(Ready!)</i>
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// - PLAYER_TAG_THRESHOLD_TAG_ID = 1025
			// - PLAYER_TAG_THRESHOLD_VALUE = 8
			// --------------------------------------------------------
			cards.Add("TRL_316", new CardDef(new Power
			{
				PowerTask = ComplexTask.Conditional(SelfCondition.CheckThreshold(RelaSign.EQ),
					new SummonTask("TRL_316t"))

			}));
		}
	}
}
