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
		private static void Define_ICC_314t3(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ SPELL - DEATHKNIGHT
			// [ICC_314t3] Doom Pact (*) - COST:5
			// - Fac: neutral, Set: icecrown,
			// --------------------------------------------------------
			// Text: [x]Destroy all minions.
			//       Remove the top card
			//       from your deck for each
			//       minion destroyed.
			// --------------------------------------------------------
			cards.Add("ICC_314t3", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new CountTask(EntityType.ALLMINIONS),
					new DestroyTask(EntityType.ALLMINIONS),
					new EnqueueNumberTask(ComplexTask.Create(
						new IncludeTask(EntityType.TOPCARDFROMDECK),
						new MoveToGraveYard(EntityType.STACK))))
			}));
		}
	}
}
