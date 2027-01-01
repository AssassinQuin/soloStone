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

#if NOSPAN
using SabberStoneCore.Model.Zones;
#else
using System;
#endif
using System.Collections.Generic;
using System.Linq;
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
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class BoomsdayCardsGen
	{
		private static void Define_BOT_912(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - PALADIN
			// [BOT_912] Kangor's Endless Army - COST:7
			// - Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: Resurrect 3 friendly Mechs. They keep any <b>Magnetic</b> upgrades.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_NUM_MINION_SLOTS = 1
			// - REQ_FRIENDLY_MINIONS_OF_RACE_DIED_THIS_GAME = 17
			// --------------------------------------------------------
			// RefTag:
			// - MODULAR = 1
			// --------------------------------------------------------
			cards.Add("BOT_912", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_NUM_MINION_SLOTS,1},{PlayReq.REQ_FRIENDLY_MINIONS_OF_RACE_DIED_THIS_GAME,17}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.GRAVEYARD),
					new FilterStackTask(SelfCondition.IsRace(Race.MECHANICAL), SelfCondition.IsDead),
					new RandomTask(3, EntityType.STACK),
					new CustomTask((g, c, s, t, stack) =>
					{
						foreach (IPlayable deadMech in stack.Playables)
						{
							if (c.BoardZone.IsFull)
								break;

							// copy and summon the base card
							IPlayable copied = Generic.Copy(in c, in s, in deadMech, Zone.PLAY);
							if (deadMech.AppliedEnchantments == null) continue;
							foreach (Enchantment magneticUpgrade in deadMech.AppliedEnchantments)
							{   // copy magnetic enchantments
								Generic.AddEnchantmentBlock(in g, magneticUpgrade.Card, (IPlayable)s, copied,
									magneticUpgrade.ScriptTag1, magneticUpgrade.ScriptTag2);
							}
						}
					}))
			}) { Configure = card => card.ConsumesHistory = true });
		}
	}
}
