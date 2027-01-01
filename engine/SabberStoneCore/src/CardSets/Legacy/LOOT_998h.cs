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
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class LootapaloozaCardsGen
	{
		private static void Define_LOOT_998h(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [LOOT_998h] Tolin's Goblet (*) - COST:3
			// - Set: lootapalooza,
			// --------------------------------------------------------
			// Text: Draw a card. Fill your hand with copies of it.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINION_TARGET = 0
			// --------------------------------------------------------
			cards.Add("LOOT_998h", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_MINION_TARGET,0}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new DrawTask(true),
					new FuncPlayablesTask(list =>
					{
						if (list.Count == 0) return null;
						IPlayable drawed = list[0];
						if (drawed == null) return null;
						Controller c = drawed.Controller;
						Card card = drawed.Card;
						int space = drawed.Controller.HandZone.FreeSpace;
						for (int i = 0; i < space; i++)
						{
							IPlayable copied = Entity.FromCard(c, card);
							copied[GameTag.DISPLAYED_CREATOR] = drawed.Id;
							c.HandZone.Add(copied);
						}
						return null;
					}))
			}));
		}
	}
}
