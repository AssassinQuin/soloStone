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
using System.Linq;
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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class Expert1CardsGen
	{
		private static void Define_EX1_407(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [EX1_407] Brawl - COST:5
			// - Fac: neutral, Set: expert1, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy all minions except one. <i>(chosen randomly)</i>
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINIMUM_TOTAL_MINIONS = 2
			// --------------------------------------------------------
			cards.Add("EX1_407", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_MINIMUM_TOTAL_MINIONS,2}}, new Power
			{
				PowerTask = new FuncNumberTask(p =>
				{
					var minions = p.Controller.BoardZone.Interactable
						.Concat(p.Controller.Opponent.BoardZone.Interactable)
						.Where(m => !m.IsDead)
						.ToArray();
					if (minions.Length < 2) return 0;
					if (p.Game.History) p.Game.PowerHistory.TargetRange(minions.Select(m => m.Id));
					var survivor = minions[p.Game.Random.Next(minions.Length)];
					p.Game.OnRandomHappened(true);
					foreach (var minion in minions)
						if (minion != survivor)
						{
							Actions.DeathContextRules.RecordDestroy(minion, p);
							minion.Destroy();
						}
					return 0;
				})
			}));
		}
	}
}
