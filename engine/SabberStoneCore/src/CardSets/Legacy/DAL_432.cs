using System;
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
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_432(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DAL_432] Witch's Brew - COST:2
			// - Set: dalaran, Rarity: epic
			// --------------------------------------------------------
			// Text: Restore #4 Health. Repeatable this turn.
			// --------------------------------------------------------
			// GameTag:
			// - NON_KEYWORD_ECHO = 1
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_TARGET_TO_PLAY = 0
			// --------------------------------------------------------
			cards.Add("DAL_432", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_TARGET_TO_PLAY,0}}, new Power
			{
				PowerTask = ComplexTask.Create(
					new HealTask(4, EntityType.TARGET),
					new CustomTask((g, c, s, t, stack) =>
					{
						var echoTags = new EntityData
						{
							{GameTag.GHOSTLY, 1}
						};
						IPlayable echoPlayable = Entity.FromCard(in c, s.Card, echoTags, c.HandZone);
						echoPlayable[GameTag.DISPLAYED_CREATOR] = s.Id;
						c.Game.AuraUpdate();
						c.Game.GhostlyCards.Add(echoPlayable.Id);
					}))
			}));
		}
	}
}
