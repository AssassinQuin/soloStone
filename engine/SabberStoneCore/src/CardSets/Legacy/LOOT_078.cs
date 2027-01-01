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
		private static void Define_LOOT_078(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [LOOT_078] Cave Hydra - COST:3 [ATK:2/HP:4]
			// - Race: beast, Set: lootapalooza, Rarity: common
			// --------------------------------------------------------
			// Text: Also damages the minions next to whomever
			//       this attacks.
			// --------------------------------------------------------
			cards.Add("LOOT_078", new CardDef(new Power
			{
				// TODO Test: Cave Hydra_LOOT_078
				Trigger = new Trigger(TriggerType.AFTER_ATTACK)
				{
					Condition = SelfCondition.IsProposedDefender(CardType.MINION),
					TriggerSource = TriggerSource.SELF,
					SingleTask = ComplexTask.Create(
						new FuncNumberTask(p =>
						{
							//Minion target = (Minion)p.Game.IdEntityDic[p.Game.ProposedDefender];
							Minion target = (Minion)p.Game.CurrentEventData.EventTarget;
							Minion[] adjacents = target.GetAdjacentMinions();
							// Both side hits land before a Poisonous Cave Hydra's kills (#93).
							using (p.Game.History ? p.Game.PowerHistory.DamageWave(adjacents.Length) : null)
								foreach (Minion adjacent in adjacents)
									adjacent.TakeDamage(p, ((Minion)p).AttackDamage);
							return 0;
						}))
				}
			}));
		}
	}
}
