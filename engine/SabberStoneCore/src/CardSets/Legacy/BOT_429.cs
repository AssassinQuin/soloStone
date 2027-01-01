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
		private static void Define_BOT_429(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - HUNTER
			// [BOT_429] Flark's Boom-Zooka - COST:8
			// - Set: boomsday, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]Summon 3 minions from
			//       your deck. They attack
			//       enemy minions, then die.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_NUM_MINION_SLOTS = 1
			// --------------------------------------------------------
			cards.Add("BOT_429", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_NUM_MINION_SLOTS,1}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new RecruitTask(3, true),
					new FuncPlayablesTask(list =>
					{
						Controller c = list[0].Controller;
						EventMetaData temp = c.Game.CurrentEventData;
						for (int i = 0; i < list.Count; i++)
						{
							Minion defender = c.Opponent.BoardZone.Random;

							if (defender == null) break;
							Generic.AttackBlock.Invoke(c, (ICharacter)list[i], defender, true, true);
							c.NumOptionsPlayedThisTurn--;
						}

						c.Game.DeathProcessingAndAuraUpdate();
						c.Game.CurrentEventData = temp;

						return null;
					}))

			}));
		}
	}
}
