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
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

namespace SabberStoneCore.CardSets
{
	public partial class NaxxCardsGen
	{
		private static void Define_FP1_018(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [FP1_018] Duplicate - COST:3
			// - Set: naxx, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Secret:</b> When a friendly minion dies, put 2 copies of it into your hand.
			// --------------------------------------------------------
			// GameTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("FP1_018", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.DEATH)
				{
					TriggerSource = TriggerSource.MINIONS,
					OrderDeathByPlay = true,
					SingleTask = ComplexTask.SecretWithHandSpace(new CustomTask((g, c, secret, victim, stack) =>
                    {
                        // An earlier Cheat Death may have moved and discounted the victim since its death.
                        for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                        {
                            var copy = Entity.FromCard(c, victim.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = secret.Id });
                            PayloadRules.MarkCopy(victim, copy);
                            Generic.AddHandPhase(c, copy);
                        }
                    }))
				}
			}) { Configure = card => {
                card.Text = "<b>Secret:</b> When a friendly minion dies, put 2 copies of it into your hand.";
                card.RefTags.Clear();
            } });
		}
	}
}
