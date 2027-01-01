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
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class LoeCardsGen
	{
		private static void Define_LOE_053(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [LOE_053] Djinni of Zephyrs - COST:5 [ATK:4/HP:6]
			// - Race: elemental, Set: loe, Rarity: epic
			// --------------------------------------------------------
			// Text: After you cast a spell on another friendly minion, cast a copy of it on this one.
			// --------------------------------------------------------
			// GameTag:
			// - 1059 = 1
			// --------------------------------------------------------
			cards.Add("LOE_053", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.AFTER_CAST)
				{
					TriggerSource = TriggerSource.FRIENDLY,
					SingleTask = new CustomTask((g, c, s, t, stack) =>
					{
						// After you cast a spell on another friendly minion, cast a copy of it on this one.
						if (!(s is SabberStoneCore.Model.Entities.Minion djinni) || djinni.Zone?.Type != Zone.PLAY) return;
						if (!(t is SabberStoneCore.Model.Entities.Spell spell) || spell.Controller != c) return;
						int friendlyTarget = spell[SabberStoneCore.Actions.Generic.FriendlyMinionSpellTarget];
						if (friendlyTarget == 0 || friendlyTarget == djinni.Id) return;
						int mode = 0;
						foreach (var entry in c.PlayHistory) if (entry.SourceId == spell.Id) mode = entry.SubOption;
						var copy = (SabberStoneCore.Model.Entities.Spell)SabberStoneCore.Model.Entities.Entity.FromCard(c, spell.Card,
							new SabberStoneCore.Model.Entities.EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
						copy.CardTarget = djinni.Id;
						SabberStoneCore.Actions.Generic.CastAutomaticSpell(c, g, copy, djinni, mode > 0 ? mode : 0, lockedTarget: true);
					})
				}
			}));
		}
	}
}
