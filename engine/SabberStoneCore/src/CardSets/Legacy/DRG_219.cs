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
		private static void Define_DRG_219(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [DRG_219] Lightning Breath - COST:3
			// - Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: [x]Deal $4 damage to a
			//       minion. If you're holding
			//       a Dragon, also damage
			//       its neighbors. @spelldmg
			// --------------------------------------------------------
			cards.Add("DRG_219", new CardDef(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } }, new Power
			{
				PowerTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, new SelfCondition(LegacyPoweredUpRules.HoldingDragon)),
                    new FlagTask(true, ComplexTask.Create(new IncludeAdjacentTask(EntityType.TARGET, true), new DamageTask(4, EntityType.STACK, true))),
                    new FlagTask(false, new DamageTask(4, EntityType.TARGET, true)))
			}) { Configure = card => {
                card.Text = "[x]Deal $4 damage to a\nminion. If you're holding\na Dragon, also damage\nits neighbors.";
                card.RefTags.Clear();
                card.PoweredUpWhen(LegacyPoweredUpRules.HoldingDragon);
            } });
		}
	}
}
