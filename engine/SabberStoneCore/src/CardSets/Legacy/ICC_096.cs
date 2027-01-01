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
		private static void Define_ICC_096(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ICC_096] Furnacefire Colossus - COST:6 [ATK:6/HP:6]
			// - Set: icecrown, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Discard all weapons from your hand and gain their stats.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ICC_096", new CardDef(new Power
			{
				InfoCardId = "ICC_096e",
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.HAND),
					new FilterStackTask(SelfCondition.IsWeapon),
					new FuncNumberTask(p => p.Sum(w => w[GameTag.DURABILITY]) + 1),
					new MathNumberIndexTask(1, 0, MathOperation.ADD, 1),
					new FuncNumberTask(p => p.Sum(w => w[GameTag.ATK])),
					new DiscardTask(EntityType.STACK),
					new AddEnchantmentTask("ICC_096e", EntityType.SOURCE, true))
			}));
		}
	}
}
