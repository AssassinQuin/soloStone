// DRG_315 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Embiggen
    {

        // 森然巨化（DRG_315e，dbf 55043）：「+2/+2。」数值附魔。定义在引擎自带的卡牌文件里、和卡表一致，没有带指纹的联赛行，
        // 挂无版本 [LeagueCard] 自动注册（阿努比萨斯之力 ULD_183e 同一条路）。
        [LeagueCard("DRG_315e", 55043, UsesLegacy = true)]
        internal static void ConfigureStatsEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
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
		private static void Define_DRG_315e(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ ENCHANTMENT - DRUID
			// [DRG_315e] Embiggened (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: +2/+2.
			// --------------------------------------------------------
			cards.Add("DRG_315e", new CardDef(new Power
			{
				// TODO [DRG_315e] Embiggened && Test: Embiggened_DRG_315e
				Enchant = global::SabberStoneCore.Enchants.Enchants.GetAutoEnchantFromText("DRG_315e")
			}));
		}
	}
}
