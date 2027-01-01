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
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class KaraCardsGen
	{
		private static void Define_KAR_073(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [KAR_073] Maelstrom Portal - COST:2
			// - Set: kara, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal_$1_damage to_all_enemy_minions. Summon_a_random
			//       1-Cost minion. @spelldmg
			// --------------------------------------------------------
			cards.Add("KAR_073", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new DamageTask(1, EntityType.OP_MINIONS, true),
					ComplexTask.SummonRandomMinion(GameTag.COST, 1))
			}));
		}
	}
}
