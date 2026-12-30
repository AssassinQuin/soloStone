// 袋底藏沙（WW_403）单卡行为文件：目标伤害 + 快枪给对手的下一张牌 +1 费（附魔 WW_403e 运行时构造登记）。
// 挂钩点：LeagueCardAttribute 自动登记；快枪判定读 Actions/KeywordRules 的 Quickdraw。
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    /// 袋底藏沙（WW_403，dbf 100359）：2 费恶魔猎手普通法术。
    /// 卡面文本「造成$3点伤害。快枪：你对手的下一张牌法力值消耗增加（1）点。」。
    /// 规则出处（Hearthstone Wiki 的 Pocket Sand 页，下载原页读过）：页面无 Rulings，按卡面文本实现。
    /// 读法：伤害走 DamageTask（$3 吃法强）；快枪按引擎口径（KeywordRules.Quickdraw：这一回合进的手牌
    /// 且从手里打出）。「对手的下一张牌 +1 费」挂沙土迷眼（WW_403e，dbf 100699，本树 facts 无行）到
    /// 对手控制者身上：手牌费用光环 +1，对手打出第一张牌时整个撤掉（冷却完毕 TTN_920e2 的同形，
    /// SUB 换 ADD）——正在打出的那张也算「下一张」（出牌路径先算费用、后发打牌事件，出牌的那张吃到
    /// +1 才撤）；不带一回合过期：跨回合留着，直到对手打出一张牌。
    /// </summary>
    internal static class PocketSand
    {
        /// <summary>沙土迷眼的卡牌 ID：本树 facts 无任何可装载行（dbf 100699 只在零售源表），运行时构造+注册面登记。</summary>
        internal const string SandId = "WW_403e";

        [LeagueCard("WW_403", 100359, Version = "8cd8c5a6a751")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            // WW_403e 运行时构造（本树 facts 无行，[LeagueCard] 会因 HasCardTableRow 无行可钉而不可用）：
            // Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表——快照按 FromId 短路、ContinuationRegistry
            // 构造遍历才能键它 Power 图里的委托（REV_316e 的同一条）。
            Cards.DeclareRuntimeDefinition(Sand = BuildSand());
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask((g, c, s, t, stack) => {
                        if (!KeywordRules.Quickdraw((IPlayable)s)) return;
                        var foe = c.Opponent;
                        new AddEnchantmentTask(SandId, EntityType.OP_CONTROLLER).Process(g, c, s, t, stack);
                        // 跨人挂附魔：附魔激活瞬间 Controller 还是施法者，HAND 光环会注册进施法者的手牌区
                        // （AddToGame 按 Owner.Controller 取区）。挂上后立刻把附魔过继给对手（暗旨 DarkBribe
                        // 的同一条 RebindController），光环随 refreshAuras 重注册进对手手牌区，PLAY_CARD
                        // 触发的 FRIENDLY 判定也翻到对手一侧。
                        foe.AppliedEnchantments?
                            .LastOrDefault(e => e.Card.Id == SandId && ReferenceEquals(e.Creator, s))
                            ?.RebindController(foe);
                    }))
            };
        }

        // 构造沙土迷眼（WW_403e，dbf 100699，零售卡表行「Your next card costs (1) more.」）：
        // 本树 facts 无行，按行值在本文件构造，Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表；
        // league 行落地后换成正规的 [LeagueCard] 单卡文件登记。
        private static Card Sand { get; set; }

        private static Card BuildSand()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Sand In Your Eyes"),
                new Tag(GameTag.CARDTEXT, "Your next card costs (1) more.")
            };
            var enchant = new Card(SandId, 100699, raw, new Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            enchant.Power = new Power {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.ADD, 1)),
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
            enchant.Implemented = true;
            return enchant;
        }
    }
}
