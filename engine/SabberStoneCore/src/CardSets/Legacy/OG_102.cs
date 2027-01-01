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
		private static void Define_OG_102(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [OG_102] Darkspeaker - COST:5 [ATK:3/HP:6]
			// - Set: og, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Swap stats with a friendly minion.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_TARGET_IF_AVAILABLE = 0
			// - REQ_MINION_TARGET = 0
			// - REQ_FRIENDLY_TARGET = 0
			// --------------------------------------------------------
			cards.Add("OG_102", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_TARGET_IF_AVAILABLE,0},{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_FRIENDLY_TARGET,0}}, new Power
			{
				InfoCardId = "OG_102e",
				PowerTask = ComplexTask.Create(
					new GetGameTagTask(GameTag.ATK, EntityType.SOURCE),
					new GetGameTagTask(GameTag.HEALTH, EntityType.SOURCE, 0, 1),
					new GetGameTagTask(GameTag.DAMAGE, EntityType.SOURCE, 0, 2),
					new MathNumberIndexTask(1, 2, MathOperation.SUB, 1),
					new GetGameTagTask(GameTag.ATK, EntityType.TARGET, 0, 2),
					new GetGameTagTask(GameTag.HEALTH, EntityType.TARGET, 0, 3),
					new GetGameTagTask(GameTag.DAMAGE, EntityType.TARGET, 0, 4),
					new MathNumberIndexTask(3, 4, MathOperation.SUB, 3),
					new AddEnchantmentTask("OG_102e", EntityType.TARGET, true),
					new MathMultiplyTask(0),
					new MathNumberIndexTask(3, 0, MathOperation.ADD, 1),
					new MathNumberIndexTask(2, 0, MathOperation.ADD),
					new AddEnchantmentTask("OG_102e", EntityType.SOURCE, true))
			}));
		}
	}
}
