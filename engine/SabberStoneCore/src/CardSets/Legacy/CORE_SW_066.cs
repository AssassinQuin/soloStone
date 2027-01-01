using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Standard
{
	public static partial class StandardProofCardsGen
	{
		private static void Define_CORE_SW_066(Dictionary<string, CardDef> cards)
		{
			cards.Add("CORE_SW_066", new CardDef(
				new Dictionary<PlayReq, int>
				{
					{ PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
					{ PlayReq.REQ_MINION_TARGET, 0 }
				},
				new Power { PowerTask = new SilenceTask(EntityType.TARGET) }));
		}
	}
}
