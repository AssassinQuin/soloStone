using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 蛋里有什么？（DRG_086e，dbf 59721）：「It's a mystery...」只是多彩龙卵（DRG_086）的记号附魔，没有数值。
    /// 自带定义里它没有行为，这里点亮 Implemented 并配一份空 Power；数值已由基文件刷新写成卡表值
    /// （2026-12-21 双版本退役，本文件就是它唯一的行为）。
    /// </summary>
    internal static class ChromaticEggEnchant
    {
        [LeagueCard("DRG_086e", 59721, Version = "578d950511a5", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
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

	public partial class DragonsCardsGen
	{
		private static void Define_DRG_086e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DRG_086e] What's in the Egg? (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: It's a mystery...@{0} is inside! <i>(Only you can see this.)</i>
			// --------------------------------------------------------
			cards.Add("DRG_086e", new CardDef(new Power
			{
				// TODO [DRG_086e] What's in the Egg? && Test: What's in the Egg?_DRG_086e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("DRG_086e")
			}));
		}
	}
}
