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
		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Define_CORE_EX1_011(cards);
			Define_CORE_CS2_189(cards);
			Define_CORE_EX1_096(cards);
			Define_CORE_GVG_085(cards);
			Define_CORE_LOOT_413(cards);
			Define_CORE_EX1_007(cards);
			Define_CORE_CS2_179(cards);
			Define_Core_CS2_200(cards);
			Define_CORE_CS2_222(cards);
			Define_CORE_CS2_024(cards);
			Define_CORE_CS2_023(cards);
			Define_CORE_CS2_029(cards);
			Define_CORE_CS2_028(cards);
			Define_CORE_CS2_108(cards);
			Define_CORE_EX1_391(cards);
			Define_CORE_AT_064(cards);
			Define_CORE_EX1_606(cards);
			Define_CORE_EX1_604(cards);
			Define_HERO_08bp(cards);
			Define_HERO_01bp(cards);

			Define_CORE_SW_066(cards);
			Define_CORE_CS2_032(cards);
			Define_TIME_045(cards);
			Define_TLC_101(cards);
			Define_TLC_101e(cards);
			ISimpleTask kindredCopy = SabberStoneCore.Actions.KindredRules.Clause(
				new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT));
			Define_TLC_226(cards, kindredCopy);
			Define_DINO_435(cards, kindredCopy);
		}
	}
}
