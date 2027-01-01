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
		private static void Define_ICC_314t2(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ SPELL - DEATHKNIGHT
			// [ICC_314t2] Army of the Dead (*) - COST:6
			// - Set: icecrown,
			// --------------------------------------------------------
			// Text: Remove the top 5 cards of your deck. Summon any minions removed.
			// --------------------------------------------------------
			cards.Add("ICC_314t2", new CardDef(new Power
			{
				PowerTask = new EnqueueTask(5, ComplexTask.Create(
					new IncludeTask(EntityType.TOPCARDFROMDECK),
					new ConditionTask(EntityType.STACK, SelfCondition.IsMinion),
					new FlagTask(true, new RemoveFromDeck(EntityType.STACK)),
					new FlagTask(true, new SummonTask(SummonSide.DEFAULT, null, true)),
					new FlagTask(false, new MoveToGraveYard(EntityType.STACK))))
			}));
		}
	}
}
