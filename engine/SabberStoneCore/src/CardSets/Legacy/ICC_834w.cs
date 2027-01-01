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
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class IcecrownCardsGen
	{
		private static void Define_ICC_834w(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- WEAPON - WARRIOR
			// [ICC_834w] Shadowmourne (*) - COST:8 [ATK:4/HP:0]
			// - Set: icecrown,
			// --------------------------------------------------------
			// Text: Also damages the minions next to whomever your hero_attacks.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DURABILITY = 3
			// --------------------------------------------------------
			cards.Add("ICC_834w", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_ATTACK)
				{
					Condition = SelfCondition.IsProposedDefender(CardType.MINION),
					TriggerSource = TriggerSource.HERO,
					SingleTask = ComplexTask.Create(
						new FuncNumberTask(p =>
						{
							//Minion target = (Minion) p.Game.IdEntityDic[p.Game.ProposedDefender];
							Minion target = (Minion)p.Game.CurrentEventData.EventTarget;
							Minion[] adjacents = target.GetAdjacentMinions();
							// Both side hits land before a Poisonous Shadowmourne's kills (#93).
							using (p.Game.History ? p.Game.PowerHistory.DamageWave(adjacents.Length) : null)
								foreach (Minion adjacent in adjacents)
									adjacent.TakeDamage(p, p.Controller.Hero.AttackDamage);
							return 0;
						}))
				}
			}));
		}
	}
}
