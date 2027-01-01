// ULD_183 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AnubisathWarbringer
    {

        // 阿努比萨斯之力（ULD_183e，dbf 54258）：「+3/+3。」数值附魔。定义在引擎自带的卡牌文件里、和卡表一致，
        // 没有带指纹的联赛行：挂无版本 [LeagueCard] 自动注册（卡塔图防御者 ULD_208 同一条路）。
        [LeagueCard("ULD_183e", 54258, UsesLegacy = true)]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) };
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
		private static void Define_ULD_183e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [ULD_183e] Anubisath Power (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: +3/+3.
			// --------------------------------------------------------
			cards.Add("ULD_183e", new CardDef(new Power
			{
				// TODO [ULD_183e] Anubisath Power && Test: Anubisath Power_ULD_183e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_183e")
			}));
		}
	}
}
