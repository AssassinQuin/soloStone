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
		private static void Define_UNG_836(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [UNG_836] Clutchmother Zavas - COST:2 [ATK:2/HP:2]
			// - Race: beast, Set: ungoro, Rarity: legendary
			// --------------------------------------------------------
			// Text: Whenever you discard this, give it +2/+2 and return it to your hand.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - InvisibleDeathrattle = 1
			// --------------------------------------------------------
			cards.Add("UNG_836", new CardDef(new Power
			{
				// TODO [UNG_836] Clutchmother Zavas
				Trigger = new Trigger(TriggerType.DISCARD)
				{
					TriggerSource = TriggerSource.SELF,
					TriggerActivation = TriggerActivation.HAND,
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.SOURCE),
						new FuncPlayablesTask(list =>
						{
							var p = (Minion)list[0];
							var newEntity = (Minion)Entity.FromCard(p.Controller, p.Card);
							p[GameTag.TAG_SCRIPT_DATA_ENT_1] = newEntity.Id;
							newEntity[GameTag.TAG_SCRIPT_DATA_ENT_1] = newEntity.Id;
							Generic.AddEnchantmentBlock(newEntity.Game, Cards.FromId("UNG_836e"), newEntity, newEntity, 0, 0, 0);
							//newEntity[GameTag.ATK] = p[GameTag.ATK] + 2;
							//newEntity[GameTag.HEALTH] = p[GameTag.HEALTH] + 2;
							newEntity.AttackDamage = p.AttackDamage + 2;
							newEntity.BaseHealth = p.BaseHealth + 2;

							// separated trigger actually
							newEntity[GameTag.REVEALED] = 1;
							newEntity.Controller.HandZone.Add(newEntity);
							newEntity[GameTag.REVEALED] = 0;
							return null;
						}))
				}
			}));
		}
	}
}
