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
		private static void Define_ICC_086(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [ICC_086] Glacial Mysteries - COST:8
			// - Set: icecrown, Rarity: epic
			// --------------------------------------------------------
			// Text: Put one of each <b>Secret</b> from your deck into
			//       the battlefield.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_SECRET_ZONE_CAP_FOR_NON_SECRET = 0
			// --------------------------------------------------------
			// RefTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ICC_086", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_SECRET_ZONE_CAP_FOR_NON_SECRET,0}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new FuncNumberTask(p =>
					{
						Controller c = p.Controller;
						Game g = p.Game;
						if (c.SecretZone.IsFull) return 0;
						IPlayable[] entities = c.DeckZone.GetAll(x => x.Card.IsSecret);
						List<int> ids = c.SecretZone.Select(x => x.Card.Identity).ToList(); // a reprint of an active Secret counts as active (#225)
						for (int i = 0; i < entities.Length; i++)
						{
							IPlayable e = entities[i];
							if (ids.Contains(e.Card.Identity)) continue;

							c.DeckZone.Remove(e);
							Generic.CastSpell(c, g, (Spell)e, null, 0);
							ids.Add(e.Card.Identity);

							if (c.SecretZone.IsFull) return 0;
						}
						return 0;
					}))
			}));
		}
	}
}
