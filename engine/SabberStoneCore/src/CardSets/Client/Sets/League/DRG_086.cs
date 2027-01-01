using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 多彩龙卵（DRG_086，dbf 55454）：5 费 0/3 的中立史诗随从。卡表文本「战吼：秘密发现一条龙作为孵化对象。亡语：破壳而出！」
    /// 规则出处（Hearthstone Wiki 的 Chromatic Egg 页，2026-12-14 下载原页读过）：卡面「Battlecry: Secretly Discover a Dragon
    /// to hatch into. Deathrattle: Hatch!」；页面没有备注一节，补丁记录里没有卡面改动；Generated cards 一节写明池是
    /// 「Discovered-summoning Dragons」（发现的龙池：自己职业加中立，Discover 类的池）。
    /// 战吼挂起一个带发现的决策战吼（DecisionBattlecryTask，上游 JAIL_831 同一条路；选出前后面的动作都等着）。
    /// 「秘密」：选中的龙留在搁置区，不进手牌——对手的观察里没有它；本体的私有标签记下选中的实体号（EggPick，34817），
    /// 再挂上「蛋里有什么？」（DRG_086e，空 Power 的记号附魔）做记号。亡语「破壳而出」：按记号找到选中的龙，本体变身成它
    /// （EffectContext.Transform，变身是当前定义的全新实体、满状态）。近似：选中后那张龙一直在搁置区到亡语结算为止，
    /// 不参与任何交互（和实体对局一致，历史记录里也只在搁置区）。
    /// 定义在引擎自带的卡牌文件里、数值和卡表一致，联赛没有它的行：本体走基行文件（无 Version）；
    /// 附魔 DRG_086e 的行为在 DRG_086e.cs（基文件刷新把它的数值写成了卡表值，fp 在行上）。
    /// </summary>
    internal static class ChromaticEgg
    {
        internal const int DbfId = 55454;
        // 私有标签：选中的孵化对象（搁置区里的实体号）。
        internal const GameTag EggPick = (GameTag)34817;

        [OfflinePool("DRG_086", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("discovered-dragons", OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DRAGON),
                new[] { "NEUTRAL" }, destination: PoolDestination.Hand)
        };

        [LeagueCard("DRG_086", 55454, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DecisionBattlecryTask("league/drg_086/v1",
                    new DiscoverThenContinueTask(OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DRAGON),
                        recipeDbfId: DbfId),
                    new CustomTask((game, controller, source, target, stack) => {
                        IPlayable chosen = stack.Playables.LastOrDefault();
                        if (chosen == null) return;
                        source[EggPick] = chosen.Id;
                        Generic.AddEnchantmentBlock(game, Cards.FromId("DRG_086e"), (IPlayable)source, (IPlayable)source);
                    })),
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    int pickId = source[EggPick];
                    if (pickId == 0 || !game.IdEntityDic.TryGetValue(pickId, out IPlayable picked)) return;
                    // 破壳：龙落在蛋死掉的位置（按定义召唤——亡语在随从移出战场之后结算， Transform 变不了已进墓地的本体）。
                    new EffectContext(game, controller.Id, source.Id, target?.Id, stack)
                        .Summon(picked.Card, EffectContext.DeathrattlePosition(controller, source));
                })
            };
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
		private static void Define_DRG_086(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_086] Chromatic Egg - COST:5 [ATK:0/HP:3]
			// - Set: dragons, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Battlecry:</b> Secretly <b>Discover</b>
			//       a Dragon to hatch into.
			//       <b>Deathrattle:</b> Hatch!
			// --------------------------------------------------------
			// GameTag:
			// - DEATHRATTLE = 1
			// - BATTLECRY = 1
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("DRG_086", new CardDef(new Power
			{
				// TODO [DRG_086] Chromatic Egg && Test: Chromatic Egg_DRG_086
				InfoCardId = "DRG_086e",
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
