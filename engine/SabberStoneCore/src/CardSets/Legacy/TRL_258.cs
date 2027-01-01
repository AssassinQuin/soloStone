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
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class TrollCardsGen
	{
		private static void Define_TRL_258(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - PRIEST
			// [TRL_258] Mass Hysteria - COST:5
			// - Fac: neutral, Set: troll, Rarity: rare
			// --------------------------------------------------------
			// Text: Force each minion to_attack another random minion.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINION_TARGET = 0
			// - REQ_ENEMY_TARGET = 0
			// --------------------------------------------------------
			cards.Add("TRL_258", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_MINION_TARGET,0},{PlayReq.REQ_ENEMY_TARGET,0}}, new Power
			{
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					Minion[] allMinions = (Minion[])IncludeTask.GetEntities(EntityType.ALLMINIONS,
						in c, s, t, null);

					if (allMinions.Length < 2)
						return;

					EventMetaData temp = g.CurrentEventData;

					if (allMinions.Length == 2)
					{
						Generic.AttackBlock(c, allMinions[0], allMinions[1], true, true);
						if (!allMinions[1].IsDead && !allMinions[0].IsDead)
							Generic.AttackBlock(c, allMinions[1], allMinions[0], true, true);
						g.DeathProcessingAndAuraUpdate();
						g.CurrentEventData = temp;
						return;
					}

					Util.DeepCloneableRandom rnd = g.Random;
					g.OnRandomHappened(true);
					allMinions.Shuffle(rnd);

					List<Minion> targets = new List<Minion>(allMinions);
					//targets.Shuffle(rnd);

					for (int i = 0; i < allMinions.Length; i++)
					{
						if (allMinions[i].IsDead) continue;

						Minion target = null;
						//int roll;
						//do
						//{
						//	roll = rnd.Next(allMinions.Length);
						//	target = allMinions[roll];
						//} while (roll == i || target.IsDead);

						targets.Shuffle(rnd);
						for (int j = targets.Count - 1; j >= 0; j--)
						{
							if (targets[j].IsDead)
							{
								targets.RemoveAt(j);
								continue;
							}

							target = targets[j];
							break;
						}

						if (target == null)
							break;

						Generic.AttackBlock(c, allMinions[i], target, true, true);
						c.NumOptionsPlayedThisTurn--;
					}
					g.DeathProcessingAndAuraUpdate();
					g.CurrentEventData = temp;
				})
			}));
		}
	}
}
