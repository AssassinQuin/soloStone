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
		private static void Define_UNG_067(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [UNG_067] The Caverns Below - COST:1
			// - Set: ungoro, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Quest:</b> Play five minions
			//       with the same name.
			//       <b>Reward:</b> Crystal Core.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 5
			// - 676 = 1
			// --------------------------------------------------------
			cards.Add("UNG_067", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
				{
					TriggerSource = TriggerSource.FRIENDLY,
					SingleTask = new FuncNumberTask(p =>
					{
						Card justPlayed = p.Game.CurrentEventData.EventSource.Card;
						List<PlayHistoryEntry> history = p.Controller.PlayHistory;
						int count = 0;
						for (int i = history.FindIndex(x => x.SourceCard.AssetId == 41222) + 1; i < history.Count; i++)
							if (history[i].SourceCard.Name == justPlayed.Name)
								count++;

						if (count <= p[GameTag.QUEST_PROGRESS]) return 0;

						p[GameTag.QUEST_CONTRIBUTOR] = justPlayed.AssetId;
						p.Game.TaskQueue.Enqueue(new QuestProgressTask("UNG_067t1"), p.Controller, p, null);

						return 0;
					})
				}
			}));
		}
	}
}
