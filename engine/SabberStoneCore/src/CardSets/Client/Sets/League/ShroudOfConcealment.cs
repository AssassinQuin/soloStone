using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 潜伏帷幕（WC_016）：「抽两张随从牌，在本回合中使用则使其获得潜行一回合。」
    /// 抽牌用引擎的 DrawMinionTask（牌库里随机两张随从）。每张抽到的牌给施法者挂一个“盯梢”附魔 WC_016e：
    /// 本家打出一张牌之后，如果正是这个回合抽到的那一张、而且还在战场上，就给它挂潜行附魔 WC_016e2；回合结束时盯梢附魔自己撤掉。
    /// 「潜行一回合」写成到你的下个回合结束时为止：文本里“本回合”和“一回合”是两种说法（条件用的是前者，时长用的是后者）；
    /// 引擎的 IsOneTurnEffect 是“本回合结束”，不够，所以这里用引擎的回合计时钟（TurnQueueRules），数施法者自己的回合结束两次。
    /// 抽到的牌没在这个回合打出去，就什么都不发生。
    /// </summary>
    internal static class ShroudOfConcealment
    {
        internal const int DbfId = 63358;
        internal const int WatchDbfId = 63698;       // WC_016e
        internal const int StealthDbfId = 71680;     // WC_016e2
        private const string WatchId = "WC_016e";
        private const string StealthId = "WC_016e2";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bf690141aca3）。
        [LeagueCard("WC_016", 63358, Version = "bf690141aca3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var drawn = stack ?? new TaskStack();
                new DrawMinionTask(Race.INVALID, 2, addToStack: true).Process(game, controller, source, target, drawn);
                foreach (IPlayable card in drawn.Playables ?? new List<IPlayable>())
                    Watch(game, controller, (IPlayable)source, card);
            }) };
        }

        private static void Watch(Game game, Controller controller, IPlayable source, IPlayable drawn)
        {
            var watch = Enchantment.GetInstance(controller, source, controller, Cards.FromId(WatchId));
            watch[GameTag.TAG_SCRIPT_DATA_NUM_1] = drawn.Id;
            watch[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
            watch.Power.Trigger.Activate(watch);
        }

        // WC_016e：盯梢。本家打出一张牌之后查一次（不管对不对都撤掉自己）；回合结束还没等到也撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9c5f9c7df4dc）。
        [LeagueCard("WC_016e", 63698, Version = "9c5f9c7df4dc")]
        internal static void ConfigureWatch(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Grant)
                },
                new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task })
            };
        }

        private static void Grant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var watch = (Enchantment)source;
            bool watched = target != null && target.Id == watch[GameTag.TAG_SCRIPT_DATA_NUM_1]
                && watch[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn;
            if (watched && target is Minion minion && minion.Zone == controller.BoardZone && !minion.ToBeDestroyed)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId(StealthId), watch, minion);
                Enchantment stealth = minion.AppliedEnchantments.Last(e => e.Card.Id == StealthId);
                TurnQueueRules.Arm(stealth, controller, 2, atEnd: true);
            }
            RemoveEnchantmentTask.Task.Process(game, controller, watch, null, stack);
        }

        // WC_016e2：潜行一回合。施法者自己的回合结束数到第二次（这个回合末、下个回合末）时撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 317a245cecb4）。
        [LeagueCard("WC_016e2", 71680, Version = "317a245cecb4")]
        internal static void ConfigureStealth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (TurnQueueRules.Tick(source, atEnd: true))
                            RemoveEnchantmentTask.Task.Process(game, controller, source, null, stack);
                    })
                }
            };
        }
    }
}
