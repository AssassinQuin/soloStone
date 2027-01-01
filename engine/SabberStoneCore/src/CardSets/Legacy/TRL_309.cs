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
		private static void Define_TRL_309(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [TRL_309] Spirit of the Tiger - COST:4 [ATK:0/HP:3]
			// - Set: troll, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]<b>Stealth</b> for 1 turn.
			//       After you cast a spell,
			//       summon a Tiger with stats
			//       equal to its Cost.
			// --------------------------------------------------------
			// GameTag:
			// - STEALTH = 1
			// --------------------------------------------------------
			cards.Add("TRL_309", new CardDef(new Power
			{
				Trigger = TriggerLibrary.SpiritTrigger(TriggerBuilder.Type(TriggerType.AFTER_CAST)
					.SetTask(new CustomTask((g, c, s, t, stack) =>
					{
						if (c.BoardZone.IsFull) return;
						// 虎的数值记在它自己的实体上（写法同灌注的魔像），不改共享的定义；并且走引擎的召唤：
						// 0 费法术召出来的 0/0 当场死掉。直接放进战场会让 0 血的虎一直留在场上。
						int n = t[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
						var tiger = (Minion)Entity.FromCard(in c, Cards.FromId("TRL_309t"),
							new EntityData { [GameTag.ATK] = n, [GameTag.HEALTH] = n, [GameTag.CREATOR] = s.Id });
						tiger.AttackDamage = n;
						tiger.BaseHealth = n;
						Generic.SummonBlock(g, tiger, -1, (IPlayable)s);
					}))
					.SetSource(TriggerSource.FRIENDLY)
					.GetTrigger())
			}));
		}
	}
}
