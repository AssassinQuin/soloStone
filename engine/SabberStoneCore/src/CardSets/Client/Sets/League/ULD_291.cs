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
    /// <summary>
    /// 腐化水源（ULD_291，dbf 54369）：1 费的萨满传说任务（奥丹姆奇兵；行里 QUEST 462、QUEST_PROGRESS_TOTAL
    /// 535 = 6，奖励指向 54370）。
    /// 卡表文本「<b>任务：</b>使用6张<b>战吼</b>牌。<b>奖励：</b>维尔纳尔之心。」
    /// 规则出处（Hearthstone Wiki 的 Corrupt the Waters 页，2026-12-20 下载原页读过）：卡面「Quest: Play 6
    /// Battlecry cards. Reward: Heart of Vir'naal.」；页面没有备注一节，奖励的功能写明「see Brann Bronzebeard
    /// Notes」——维尔纳尔之心就是你这一回合的铜须布莱恩。
    /// 进度：每张从手里打出的战吼牌推进一格（PLAY_CARD 触发 + BATTLECRY 标签判「战吼牌」——随从和别的
    /// 牌型带战吼标签的都算；从手外打出的不算，PLAY_CARD 只在手里出牌的路上发）。凑满 6 格当场换上奖励
    /// 维尔纳尔之心（ReplaceHeroPower 换英雄技能，照 HeroSwapRules 激活它的触发），然后任务退场进墓地
    /// （照 QuestRules.Advance 的收尾：REVEALED、出任务位、进墓地）。
    /// 这张任务没有走 QuestDefinition：三种奖励类别（CardToHand / PlayerEffect / NextStepIntoPlay）没有
    /// 「换英雄技能」这一种，而 QuestRules.GrantReward 的每个类别都要一张真实存在的奖励牌。换英雄技能走
    /// 引擎现成的 ReplaceHeroPower（MechanicProof.HeroPower 同一条路），在进度任务里当场做——与
    /// 号令元素（SW_031）的单段任务线同一个手工收尾的写法；引擎哪天补了 HeroPowerSwap 之类的奖励类别，
    /// 这两张一起换回 QuestDefinition。
    /// 维尔纳尔之心（ULD_291p，dbf 54370）：2 费英雄技能「Your <b>Battlecries</b> trigger twice this turn.」
    /// （自带行：HERO_POWER 类型、费用 2）。用它 = 挂附魔 ULD_291pe 给自己（AddEnchantmentTask）。
    /// 附魔 ULD_291pe（dbf 54374）：玩家光环把 EXTRA_BATTLECRIES_BASE 设 1——和铜须布莱恩自己的光环同一
    /// 个标签，出牌路径照常把战吼多结算一次（PlayCard 的 ExtraBattlecry 分支）；一回合附魔（自带行带
    /// TAG_ONE_TURN_EFFECT 338）回合结束随引擎的一回合附魔一起收走。深岩矿工布莱恩（DEEP_020e）同一写法。
    /// 三张定义都在引擎自带的卡牌文件里，联赛没有行、没有指纹可钉：不挂 [LeagueCard]，照 ULD_208 的做法
    /// 挂 [LeagueCard] 自动注册。
    /// </summary>
    internal static partial class CorruptTheWaters
    {
        internal const int DbfId = 54369;
        internal const int EnchantDbfId = 54374;
        internal const string HeartPowerId = "ULD_291p";
        internal const string EnchantId = "ULD_291pe";

        [LeagueCard("ULD_291", 54369, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p[GameTag.BATTLECRY] == 1),
                SingleTask = new CustomTask(Progress)
            } };
        }

        // 一张己方打出的战吼牌推进一格；凑满 6 格当场换上维尔纳尔之心并退场。
        private static void Progress(SabberStoneCore.Model.Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (!(source is Spell quest) || quest.Zone != controller.SecretZone) return;
            if (!(target is IPlayable played) || played.Controller != controller) return;
            int progress = quest[GameTag.QUEST_PROGRESS] + 1;
            quest[GameTag.QUEST_PROGRESS] = progress;
            if (progress < quest[GameTag.QUEST_PROGRESS_TOTAL]) return;

            // 奖励：换上维尔纳尔之心（ReplaceHeroPower + 激活新技能的触发）。
            new ReplaceHeroPower(Cards.FromId(HeartPowerId)).Process(game, controller, quest, null);
            HeroSwapRules.ActivateHeroPowerTrigger(controller.Hero);
            // 任务完成退场（照 QuestProgressTask 的收尾：REVEALED、出任务位、进墓地）。这张手工任务没有
            // QuestDefinition 行，SecretZone.Add 走老式任务那条路——只写 Quest 槽、不进 LimitedZone 的基础
            // 数组，所以退场只清 Quest 槽再进墓地；调 SecretZone.Remove 会拿它手牌时代留下的 ZonePosition
            // 去压实基础数组，越界（IndexOutOfRangeException），QuestProgressTask 自己也从不调它。
            quest[GameTag.REVEALED] = 1;
            controller.SecretZone.Quest = null;
            controller.GraveyardZone.Add(quest);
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
		private static void Define_ULD_291(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [ULD_291] Corrupt the Waters - COST:1
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Quest:</b> Play 6 <b>Battlecry</b>
			//       cards.
			//       <b>Reward:</b> Heart of Vir'naal.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - QUEST = 1
			// - QUEST_PROGRESS_TOTAL = 6
			// - 676 = 1
			// - 839 = 1
			// - QUEST_REWARD_DATABASE_ID = 54370
			// --------------------------------------------------------
			// RefTag:
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("ULD_291", new CardDef(new Power
			{
				// TODO [ULD_291] Corrupt the Waters && Test: Corrupt the Waters_ULD_291
				InfoCardId = "ULD_291pe",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
