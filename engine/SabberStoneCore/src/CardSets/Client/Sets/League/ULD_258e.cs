// ULD_258 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;
using System.Linq;
using System;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Armagedillo
    {

        // 坚不可摧（ULD_258e，dbf 53801）：「硕铠鼠使其获得属性值提高。」+2/+2 的数值附魔。定义在引擎自带的卡牌文件里、
        // 和卡表一致，没有带指纹的联赛行：挂无版本 [LeagueCard] 自动注册（阿努比萨斯之力 ULD_183e 同一条路）。
        [LeagueCard("ULD_258e", 53801, UsesLegacy = true)]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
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
		private static void Define_ULD_258e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [ULD_258e] Tough (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: Increased stats from Armagedillo.
			// --------------------------------------------------------
			cards.Add("ULD_258e", new CardDef(new Power
			{
				// TODO [ULD_258e] Tough && Test: Tough_ULD_258e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_258e")
			}));
		}
	}
}
