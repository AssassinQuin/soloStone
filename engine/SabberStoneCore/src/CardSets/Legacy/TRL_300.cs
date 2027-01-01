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
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class TrollCardsGen
	{
		private static void Define_TRL_300(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [TRL_300] Shirvallah, the Tiger - COST:25 [ATK:7/HP:5]
			// - Race: beast, Set: troll, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Divine Shield</b>, <b>Rush</b>, <b>Lifesteal</b>
			//        Costs (1) less for each Mana
			//       you've spent on spells.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DIVINE_SHIELD = 1
			// - LIFESTEAL = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("TRL_300", new CardDef(new Power
			{
				Aura = new AdaptiveCostEffect(
					initialisationFunction: p =>
					{
						int sum = 0;
						for (int i = 0; i < p.Controller.PlayHistory.Count; i++)
							if (p.Controller.PlayHistory[i].SourceCard.Type == CardType.SPELL)
								sum += p.Game.IdEntityDic[p.Controller.PlayHistory[i].SourceId][
									GameTag.TAG_LAST_KNOWN_COST_IN_HAND];

						return -sum;
					},
					triggerValueFunction: p => -p[GameTag.TAG_LAST_KNOWN_COST_IN_HAND],
					trigger: TriggerType.CAST_SPELL,
					triggerSource: TriggerSource.FRIENDLY)
			}));
		}
	}
}
