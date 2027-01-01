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
using static SabberStoneCore.Tasks.SimpleTasks.RitualTask;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class OgCardsGen
	{
		private static void Define_OG_303(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [OG_303] Cult Sorcerer - COST:2 [ATK:3/HP:2]
			// - Set: og, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b><b>Spell Damage</b> +1</b>
			//       After you cast a spell,
			//       give your C'Thun +1/+1
			//       <i>(wherever it is).</i>
			// --------------------------------------------------------
			// GameTag:
			// - SPELLPOWER = 1
			// - RITUAL = 1
			// --------------------------------------------------------
			cards.Add("OG_303", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_CAST)
				{
					TriggerSource = TriggerSource.FRIENDLY,
					SingleTask = new RitualTask(1)
				}
			}));
		}
	}
}
