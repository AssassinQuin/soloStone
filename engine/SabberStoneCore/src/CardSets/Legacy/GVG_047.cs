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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GvgCardsGen
	{
		private static void Define_GVG_047(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - ROGUE
			// [GVG_047] Sabotage - COST:4
			// - Set: gvg, Rarity: epic
			// --------------------------------------------------------
			// Text: Destroy a random enemy minion. <b>Combo:</b> And your opponent's weapon.
			// --------------------------------------------------------
			// GameTag:
			// - COMBO = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_ENEMY_TARGET = 0
			// - REQ_MINION_TARGET = 0
			// --------------------------------------------------------
			cards.Add("GVG_047", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_ENEMY_TARGET,0},{PlayReq.REQ_MINION_TARGET,0}}, new Power
			{
				PowerTask = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS),
				// Combo: also the weapon, even when there is no minion to destroy (an empty random pick must not end the task).
				ComboTask = new CustomTask((g, c, s, t, stack) =>
				{
					var minions = IncludeTask.GetEntities(EntityType.OP_MINIONS, c, s, t, null);
					if (minions.Count > 0)
					{
						var victim = minions[g.Random.Next(minions.Count)];
						g.OnRandomHappened(true);
						Actions.DeathContextRules.RecordDestroy(victim, s);
						victim.Destroy();
					}
					var weapon = c.Opponent.Hero.Weapon;
					if (weapon != null)
					{
						Actions.DeathContextRules.RecordDestroy(weapon, s);
						weapon.Destroy();
					}
				})
			}));
		}
	}
}
