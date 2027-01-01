using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 土狼（ULD_154t，dbf 53923）：土狼头领（ULD_154）战吼召唤的两只 2/2 白板土狼；自带文件里的定义和卡表一致，没有卡表行。
    /// </summary>
    internal static class LeagueCard_ULD_154t
    {
        [LeagueCard("ULD_154t", 53923, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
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

	public partial class UldumCardsGen
	{
		private static void Define_ULD_154t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [ULD_154t] Hyena (*) - COST:2 [ATK:2/HP:2]
			// - Race: beast, Set: uldum,
			// --------------------------------------------------------
			cards.Add("ULD_154t", new CardDef(new Power
			{
				// TODO [ULD_154t] Hyena && Test: Hyena_ULD_154t
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
