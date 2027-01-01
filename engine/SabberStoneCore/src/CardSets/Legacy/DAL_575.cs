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
		private static void Define_DAL_575(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DAL_575] Khadgar - COST:2 [ATK:2/HP:2]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: Your cards that summon minions summon twice_as_many.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DAL_575", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_SUMMON)
					.SetTask(new CustomTask((g, c, s, t, stack) =>
						{
							if (t.Controller.BoardZone.IsFull) return;

							Entity.FromCard(t.Controller, t.Card,
								new EntityData { { GameTag.COPIED_BY_KHADGAR, 1 } },
								c.BoardZone, zonePos: t.ZonePosition + 1, creator: in s);
						}))
					.SetCondition(new SelfCondition(p => p.Game.CurrentEventData.EventSource != p
														 && p[GameTag.COPIED_BY_KHADGAR] != 1))
					.SetSource(TriggerSource.FRIENDLY_EVENT_SOURCE)
			}));
		}
	}
}
