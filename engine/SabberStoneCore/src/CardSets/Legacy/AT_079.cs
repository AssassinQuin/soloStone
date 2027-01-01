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
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class TgtCardsGen
	{
		private static void Define_AT_079(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [AT_079] Mysterious Challenger - COST:6 [ATK:6/HP:6]
			// - Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Put one of each <b>Secret</b> from your deck into the battlefield.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("AT_079", new CardDef(new Power
			{
				// Pick distinct Secrets in random order, skipping ones already in play, until the Secret zone is full.
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.DECK),
					new FilterStackTask(SelfCondition.IsSecret),
					new FuncPlayablesTask(stack =>
					{
						if (stack == null || stack.Count == 0) return null;
						Controller c = stack[0].Controller;
						var candidates = new List<IPlayable>();
						foreach (var secret in stack)
						{
							if (c.SecretZone.HasSameCard(secret.Card)) continue;
							if (candidates.Any(s => s.Card.IsSameCardAs(secret.Card))) continue;
							candidates.Add(secret);
						}
						while (candidates.Count > 0 && !c.SecretZone.IsFull)
						{
							IPlayable pick = candidates[c.Game.Random.Next(candidates.Count)];
							if (candidates.Count > 1)
								c.Game.OnRandomHappened(true);
							candidates.Remove(pick);
							ComplexTask.PlaceSecretFromDeck((Spell)pick);
						}
						return null;
					}))
			}));
		}
	}
}
