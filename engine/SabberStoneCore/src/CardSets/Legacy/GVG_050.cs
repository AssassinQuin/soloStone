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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GvgCardsGen
	{
		private static void Define_GVG_050(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - WARRIOR
			// [GVG_050] Bouncing Blade - COST:3
			// - Set: gvg, Rarity: epic
			// --------------------------------------------------------
			// Text: Deal $1 damage to a random minion. Repeat until a minion dies. @spelldmg
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINIMUM_TOTAL_MINIONS = 1
			// --------------------------------------------------------
			cards.Add("GVG_050", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_MINIMUM_TOTAL_MINIONS,1}}, new Power
			{
				// Each hit picks a random minion that can still lose a Divine Shield or Health (an Immune, untouchable or
				// Commanding-Shout-floored one could never end the loop), and the loop stops as soon as any minion has died.
				// Retail caps the spell at 80 hits.
				PowerTask = new CustomTask((g, c, s, t, stack) =>
				{
					var spell = s as IPlayable;
					for (int hits = 0; hits < 80; hits++)
					{
						var pool = new List<Minion>();
						foreach (var board in new[] { g.Player1.BoardZone.Interactable, g.Player2.BoardZone.Interactable })
							foreach (var m in board)
								if (!m.ToBeDestroyed && m.Health > 0 && !m.IsImmune
									&& (m.HasDivineShield || m.Health > m[GameTag.HEALTH_MINIMUM]))
									pool.Add(m);
						if (pool.Count == 0) return;
						var hit = pool[g.Random.Next(pool.Count)];
						g.OnRandomHappened(true);
						Generic.DamageCharFunc.Invoke(spell, hit, 1, true);
						// untouchable-ok: Damage resolution must observe every pending death.
						if (g.Player1.BoardZone.Any(m => m.ToBeDestroyed || m.Health <= 0) || g.Player2.BoardZone.Any(m => m.ToBeDestroyed || m.Health <= 0)) return;
					}
				})
			}));
		}
	}
}
