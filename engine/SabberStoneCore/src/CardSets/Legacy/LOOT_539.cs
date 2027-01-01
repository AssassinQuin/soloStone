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
		private static void Define_LOOT_539(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [LOOT_539] Spiteful Summoner - COST:7 [ATK:4/HP:4]
			// - Fac: neutral, Set: lootapalooza, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Reveal a spell
			//       from your deck. Summon
			//        a random minion with
			//       the same Cost.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("LOOT_539", new CardDef(new Power
			{
				// #383: the selected spell is revealed to both seats through the shared reveal helper (Spire Security's shape):
				// a REVEAL_CARD block with Show/Hide, the spell staying in the deck and other deck cards staying hidden.
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.DECK),
					new FilterStackTask(SelfCondition.IsSpell),
					new RandomTask(1, EntityType.STACK),
					new CustomTask((g, c, s, t, stack) => {
						if (stack?.Playables != null && stack.Playables.Count > 0)
							SabberStoneCore.Actions.Generic.RevealCardBlock((IPlayable)s, stack.Playables[0]);
					}),
					new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
					new FlagTask(true, ComplexTask.Create(
						new GetGameTagTask(GameTag.COST, EntityType.STACK),
						new RandomMinionNumberTask(GameTag.COST),
						new SummonTask())))
			}));
		}
	}
}
