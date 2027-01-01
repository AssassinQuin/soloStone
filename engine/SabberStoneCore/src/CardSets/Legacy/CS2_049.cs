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
using SabberStoneCore.Model;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.Enchants.Enchants;
using SabberStoneCore.src.Loader;
using System.Collections;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class CoreCardsGen
	{
		private static void Define_CS2_049(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - SHAMAN
			// [CS2_049] Totemic Call (*) - COST:2
			// - Fac: neutral, Set: core, Rarity: free
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Summon a random Totem.
			// --------------------------------------------------------
			// Entourage: CS2_050, CS2_051, CS2_052, NEW1_009
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_NUM_MINION_SLOTS = 1
			// - REQ_ENTIRE_ENTOURAGE_NOT_IN_PLAY = 0
			// --------------------------------------------------------
			cards.Add("CS2_049", new CardDef(new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" }, new Dictionary<PlayReq, int>() { { PlayReq.REQ_NUM_MINION_SLOTS, 1 }, { PlayReq.REQ_ENTIRE_ENTOURAGE_NOT_IN_PLAY, 0 } }, new Power
			{
				PowerTask = SpecificTask.TotemicCall
			}));
		}
	}
}
