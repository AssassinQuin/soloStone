// ULD_291 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CorruptTheWaters
    {

        // 维尔纳尔之心（ULD_291p）：2 费英雄技能，用它给自己挂 ULD_291pe（本回合战吼触发两次）。
        [LeagueCard("ULD_291p", 54370, UsesLegacy = true)]
        internal static void ConfigureHeartPower(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(EnchantId, EntityType.CONTROLLER) };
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
		private static void Define_ULD_291p(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ HERO_POWER - SHAMAN
			// [ULD_291p] Heart of Vir'naal (*) - COST:2
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: <b>Hero Power</b>
			//       Your <b>Battlecries</b> trigger twice this turn.
			// --------------------------------------------------------
			// RefTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_291p", new CardDef(new Power
			{
				// TODO [ULD_291p] Heart of Vir'naal && Test: Heart of Vir'naal_ULD_291p
				InfoCardId = "ULD_291pe",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
