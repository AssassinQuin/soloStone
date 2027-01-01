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
		private static void Define_OG_173(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [OG_173] Blood of The Ancient One - COST:9 [ATK:9/HP:9]
			// - Set: og, Rarity: epic
			// --------------------------------------------------------
			// Text: If you control two of these
			//       at the end of your turn, merge them into 'The Ancient One'.
			// --------------------------------------------------------
			cards.Add("OG_173", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.TURN_END)
				{
					Condition = new SelfCondition(p => p.Controller.BoardZone.GetAll(m => m.Card.Id == "OG_173").Length > 1),
					SingleTask = ComplexTask.Create(
						new IncludeTask(EntityType.MINIONS),
						new FilterStackTask(SelfCondition.IsCardId("OG_173")),
						new CountTask(EntityType.STACK),
						new FuncPlayablesTask(p =>
						{
							if (p.Count < 2)
								return p;
							Controller c = p[0].Controller;
							for (int i = 0; i < p.Count; i++)
								p[i].Destroy();
							c.Game.GraveYard(); // forced death phase
							var ancientOne = (Minion)Entity.FromCard(c, Cards.FromId("OG_173a"));
							Generic.SummonBlock.Invoke(c.Game, ancientOne, c.BoardZone.SlotCount, p[0]);
							return p;
						}))

				}
			}));
		}
	}
}
