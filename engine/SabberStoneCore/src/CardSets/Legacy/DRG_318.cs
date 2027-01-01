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
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_318(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [DRG_318] Breath of Dreams - COST:2
			// - Fac: neutral, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Draw a card. If you're holding a Dragon, gain an empty Mana Crystal.
			// --------------------------------------------------------
			cards.Add("DRG_318", new CardDef(new Power
			{
				// Draw a card. If you're holding a Dragon, gain an empty Mana Crystal.
				// The draw resolves first, so a drawn Dragon satisfies the held-Dragon check (Card.IsRace, dual-type aware).
				PowerTask = ComplexTask.Create(
					new DrawTask(),
					new ConditionTask(EntityType.SOURCE, SelfCondition.IsDragonInHand),
					new FlagTask(true, new ManaCrystalEmptyTask(1)))
			}));
		}
	}
}
