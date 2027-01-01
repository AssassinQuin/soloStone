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
		private static void Define_UNG_061(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- WEAPON - ROGUE
			// [UNG_061] Obsidian Shard - COST:4 [ATK:3/HP:0]
			// - Set: ungoro, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]Costs (1) less for each
			//       card you've played from
			//       another class.
			// --------------------------------------------------------
			// GameTag:
			// - DURABILITY = 3a
			// --------------------------------------------------------
			cards.Add("UNG_061", new CardDef(new Power
			{
				// TODO: possible performance hit
				Aura = new AdaptiveCostEffect(p =>
				{
					List<PlayHistoryEntry> history = p.Controller.PlayHistory;
					CardClass heroClass = p.Controller.HeroClass;
					int count = 0;
					for (int i = 0; i < history.Count; i++)
						if (history[i].SourceCard.Class != heroClass)
							count++;
					return count;
				})
				//{
				//	UpdateTrigger = (TriggerType.AFTER_PLAY_CARD, TriggerSource.FRIENDLY, null)
				//}
			}));
		}
	}
}
