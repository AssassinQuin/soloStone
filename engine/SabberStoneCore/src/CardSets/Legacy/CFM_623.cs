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
	public partial class GangsCardsGen
	{
		private static void Define_CFM_623(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [CFM_623] Greater Arcane Missiles - COST:7
			// - Set: gangs, Rarity: epic
			// --------------------------------------------------------
			// Text: Shoot three missiles at random enemies that deal $3 damage each. @spelldmg
			// --------------------------------------------------------
			cards.Add("CFM_623", new CardDef(new Power
			{
				PowerTask = SplitHits.Inline(3, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 3, true), deathProcessing: true)
			}) { Configure = card => {
                card.Text = "Shoot three missiles at random enemies that deal $3 damage each.";
                card.RefTags.Clear();
            } });
		}
	}
}
