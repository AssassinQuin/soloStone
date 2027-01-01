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
		private static void Define_UNG_919(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [UNG_919] Swamp King Dred - COST:7 [ATK:9/HP:9]
			// - Race: beast, Set: ungoro, Rarity: legendary
			// --------------------------------------------------------
			// Text: After your opponent plays a minion, attack_it.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("UNG_919", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
				{
					TriggerSource = TriggerSource.ENEMY,
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.SOURCE),
						new IncludeTask(EntityType.EVENT_SOURCE, addFlag: true),
						new FuncPlayablesTask(plist =>
						{
							if (plist.Count < 2) return null;
							var source = (ICharacter)plist[0];
							var target = (ICharacter)plist[1];
							if (target.Card.Untouchable)
								return null;
							EventMetaData temp = source.Game.CurrentEventData;
							Generic.AttackBlock.Invoke(source.Controller, source, target, true, false);
							source.Game.CurrentEventData = temp;
							source.Controller.NumOptionsPlayedThisTurn--;
							return null;
						}))
				}
			}));
		}
	}
}
