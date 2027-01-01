// 猎人多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    /// 猎人这一批。一卡一个类，[LeagueCard] 自动注册；
    /// 灵种（REV_360 一族）的休眠走引擎现成的 DormantRules（Card.Dormant 定义，召唤时自动入眠、
    /// 回合开始跳表、Accelerate 提前唤醒）；观赏鸟类的「无论它们在哪」是按卡牌身份的光环
    /// （战场+手牌+牌库，进场即挂 VAC_408e，之后产生的复制也吃）。
    /// </summary>

    // ------------------------------------------------------------------ VAC_408 观赏鸟类

    /// <summary>
    /// 观赏鸟类（VAC_408）：「从你的牌库中发现一张随从牌。使其所有的复制获得+2/+1（无论它们在哪）。」
    /// 选项是牌库里每张不同的随从牌（同一张牌的多个复制、含重印，按卡牌身份合成一个选项——
    /// DeckbuildingRules.DistinctByIdentity 的分组，写法同液压压裂的现有实体选择）；
    /// 回答后先往手里加选中牌的一张复制，再给牌库、手牌、战场上这张牌的全部实体挂 VAC_408e。
    /// 「无论它们在哪」跟卡牌身份走：身份光环盖住战场、手牌、牌库，之后才产生的复制（变形、
    /// 召唤、洗入、抽到）进场即挂 VAC_408e。
    /// </summary>
    internal static class Birdwatching
    {
        internal const int DbfId = 106574;
        internal const int EnchantDbfId = 114951;    // VAC_408e
        private const string EnchantId = "VAC_408e";

        // tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 180fa5a3c468）。
        [LeagueCard("VAC_408", 106574, Version = "180fa5a3c468")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「发现」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 牌库里每张不同的随从牌出一个选项（按卡牌身份分组：同一张卡的重印也算同一张，DeckbuildingRules.DistinctByIdentity）；
        // 牌库里没有随从就没有选择、什么也不发生。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                DeckbuildingRules.DistinctByIdentity(c, p => p.Card.Type == CardType.MINION)
                    .Select(group => group.First()).ToList(),
                Resolve));

        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            if (!controller.HandZone.IsFull)
                Generic.AddHandPhase(controller, Entity.FromCard(controller, chosen.Card));
            // 「无论它们在哪」跟卡牌身份走：按身份的光环盖住战场、手牌、牌库，之后才产生的复制（变形造出的、
            // 召唤的、抽到洗进的）进场即挂 VAC_408e。原先按结算那一刻的实体点挂，变形出的新复制不吃
            // （实机 game-2026_12_22_19_05_07-01 第 21 步：后台保镖变形出的复制带 +2/+1，共 6/6）。
            var hero = controller.Hero;
            foreach (var type in new[] { AuraType.BOARD, AuraType.HAND_AND_DECK })
                new Aura(type, EnchantId)
                {
                    Condition = new SelfCondition(p => p.Card.Id == chosen.Card.Id)
                }.Activate(hero);
        }

        // VAC_408e：+2/+1。
        // tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1854e9a53de5）。
        [LeagueCard("VAC_408e", 114951, Version = "1854e9a53de5")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
        }
    }

    // ------------------------------------------------------------------ VAC_409 鹦鹉乐园

    /// <summary>
    /// 鹦鹉乐园（VAC_409）：地标。「你的下一张战吼随从牌的法力值消耗减少（1）点。
    /// 在你使用一张战吼随从牌后，重新开启本地标。」
    /// 激活时把 VAC_409e 挂在地标自己身上：附魔带一个手牌光环（战吼随从牌 -1 费）和一个
    /// AFTER_PLAY_CARD 触发（自己打出战吼随从后撤掉附魔并把地标重新开启，写法同 TTN_450e 的撤附魔）。
    /// 费用在打出时先按减过的费用支付，触发在整次使用结算完之后才跑，所以顺序是对的。
    /// </summary>
    internal static class ParrotSanctuary
    {
        internal const int DbfId = 106576;
        internal const int EnchantDbfId = 114950;    // VAC_409e
        private const string EnchantId = "VAC_409e";

        private static readonly SelfCondition BattlecryMinionCard =
            new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card[GameTag.BATTLECRY] == 1);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5790dea253e4）。
        [LeagueCard("VAC_409", 106576, Version = "5790dea253e4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.None,
                Task = new CustomTask((game, controller, source, target, stack) =>
                    // 附魔挂在英雄身上（整局都在场）：引擎明确不支持挂在地标上的光环附魔
                    // （AddEnchantmentBlock 里对 BoardObject + Aura 直接跳过），地标经 Creator 带着传。
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, controller.Hero)) } };
        }

        // VAC_409e：手牌里的战吼随从牌 -1 费；自己打出战吼随从后撤掉并把地标重新开启。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c8b8c465dfdf）。
        [LeagueCard("VAC_409e", 114950, Version = "c8b8c465dfdf")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.AddCost(-1)) { Condition = BattlecryMinionCard },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(played => played.Card.Type == CardType.MINION
                        && played.Card[GameTag.BATTLECRY] == 1),
                    SingleTask = StateTaskList.Chain(RemoveEnchantmentTask.Task, ReopenLocation) } };
        }

        // 撤掉附魔后把地标重新开启（清疲劳和冷却，引擎现成的 Reopen）；地标是附魔的 Creator。
        private static readonly ISimpleTask ReopenLocation = new CustomTask((game, controller, source, target, stack) => {
            if (source is Enchantment enchantment && enchantment.Creator is BoardObject location &&
                location.Zone == controller.BoardZone)
                LocationRules.Reopen(location);
        });
    }

    // ------------------------------------------------------------------ WC_007 毒蛇花

    /// <summary>
    /// 毒蛇花（WC_007）：「使一只友方野兽获得剧毒。」目标限定友方随从（野兽），
    /// 挂 WC_007e（剧毒）。写法同 nurturing nature（CATACLYSM）那类友方野兽指定。
    /// </summary>
    internal static class Serpentbloom
    {
        internal const int DbfId = 63334;
        internal const int EnchantDbfId = 63692;     // WC_007e
        private const string EnchantId = "WC_007e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea829a011c57）。
        [LeagueCard("WC_007", 63334, Version = "ea829a011c57")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST } });
            card.Power = new Power { PowerTask = new AddEnchantmentTask(EnchantId, EntityType.TARGET) };
        }

        // WC_007e：剧毒。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 761e3bf05162）。
        [LeagueCard("WC_007e", 63692, Version = "761e3bf05162")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(
                new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)) };
        }
    }

    // ------------------------------------------------------------------ BAR_801 击伤猎物

    /// <summary>
    /// 击伤猎物（BAR_801）：「造成$1点伤害。召唤一只1/1并具有突袭的土狼。」
    /// 伤害吃法术强度（文本里的 $1），土狼用引擎自带的 BAR_035t（迅捷土狼，1/1 突袭）。
    /// 行为与引擎自带 CORE 扩展里的同名卡（Client/Sets/CORE/HunterRogue/WoundPrey）一致。
    /// </summary>
    internal static class WoundPrey
    {
        internal const int DbfId = 63195;
        internal const string HyenaId = "BAR_035t";   // 迅捷土狼，自带定义（1/1 突袭）

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                if (ctx.TargetId is int target) ctx.Damage(target, 1, spellDamage: true);
                ctx.Summon(HyenaId);
                return TaskState.COMPLETE;
            }) };
        }
    }

    // ------------------------------------------------------------------ RLK_828 奎尔萨拉斯的希望

    /// <summary>
    /// 奎尔萨拉斯的希望（RLK_828）：武器。「在你的英雄攻击后，使你的所有随从获得+1/+1（无论它们在哪）。」
    /// 武器上挂 AFTER_ATTACK 触发（TriggerSource.HERO 是自己英雄的攻击，写法同碎骨手斧），
    /// 给手牌、牌库、战场上自己的全部随从牌挂 RLK_828e。
    /// 「无论它们在哪」按结算那一刻有的实体算：之后才新产生的复制不挂，差别见报告。
    /// </summary>
    internal static class HopeOfQuelThalas
    {
        internal const int DbfId = 84400;
        internal const int EnchantDbfId = 84401;     // RLK_828e
        private const string EnchantId = "RLK_828e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 52193da1590d）。
        [LeagueCard("RLK_828", 84400, Version = "52193da1590d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var creator = (IPlayable)source;
                    var enchant = Cards.FromId(EnchantId);
                    foreach (var minion in controller.HandZone.Cast<IPlayable>().Concat(controller.DeckZone)
                        .Concat(controller.BoardZone).Where(p => p.Card.Type == CardType.MINION).ToArray())
                        Generic.AddEnchantmentBlock(game, enchant, creator, minion);
                }) } };
        }

        // RLK_828e：+1/+1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 168d8728063d）。
        [LeagueCard("RLK_828e", 84401, Version = "168d8728063d")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
        }
    }

    // ------------------------------------------------------------------ SW_460 集群撕咬

    /// <summary>
    /// 集群撕咬（SW_460）：「选择一个敌方随从，使你的所有随从攻击该随从，并将死亡的友方随从移回你的手牌。」
    /// 逐个对自己的随从走引擎的攻击（写法同战刃挑战者）；目标死透或随从死透就停。
    /// 攻击全部结算完后把死掉的攻手按死亡先后移回手牌（Generic.ReturnToHandBlock，写法同死亡使者萨鲁法尔）；
    /// 手牌满了回不去的就留在墓地。
    /// </summary>
    internal static class DevouringSwarm
    {
        internal const int DbfId = 65044;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4570de7f691a）。
        [LeagueCard("SW_460", 65044, Version = "4570de7f691a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion enemy) || enemy.Zone != enemy.Controller.BoardZone) return;
                var attackers = controller.BoardZone.Interactable.ToArray();
                foreach (var minion in attackers)
                {
                    if (enemy.Zone != enemy.Controller.BoardZone || enemy.IsDead) break;
                    if (minion.Zone != controller.BoardZone || minion.Untouchable) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, minion, enemy);
                }
                foreach (var minion in attackers.Where(m => m.Zone.Type == Zone.GRAVEYARD).ToArray())
                    Generic.ReturnToHandBlock(controller, minion);
            }) };
        }
    }

    // ------------------------------------------------------------------ TTN_078 神话观测者

    /// <summary>
    /// 神话观测者（TTN_078）：「在你召唤一个攻击力高于本随从的随从后，使所有友方随从获得+1攻击力。」
    /// AFTER_SUMMON 触发（TriggerSource.FRIENDLY 是自己的召唤），条件比较事件源和自己的当前攻击力；
    /// 命中就给全部友方随从挂 TTN_078e。休眠随从的触发器引擎本来就停着，唤醒后照常生效。
    /// </summary>
    internal static class ObserverOfMyths
    {
        internal const int DbfId = 97047;
        internal const int EnchantDbfId = 97048;     // TTN_078e
        private const string EnchantId = "TTN_078e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea9f726c0a42）。
        [LeagueCard("TTN_078", 97047, Version = "ea9f726c0a42")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.FRIENDLY,
                // 触发器的 Condition 拿到的是事件源（被召唤的随从），持有者自己的判断走 OwnerCondition。
                Condition = new SelfCondition(source => source is Minion summoned && summoned.Zone == summoned.Controller.BoardZone),
                OwnerCondition = new SelfCondition(owner => owner is Minion self
                    && self.Zone == self.Controller.BoardZone && !self.IsDormant),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 触发器任务里 source 是持有者（本随从），事件源（被召唤的随从）作为 target 进来。
                    if (!(source is Minion self) || !(target is Minion summoned) ||
                        summoned.AttackDamage <= self.AttackDamage) return;
                    new AddEnchantmentTask(EnchantId, EntityType.MINIONS).Process(game, controller, source, target, stack);
                }) } };
        }

        // TTN_078e：+1 攻击力。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 16ac3a763e7a）。
        [LeagueCard("TTN_078e", 97048, Version = "16ac3a763e7a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
        }
    }

    // ------------------------------------------------------------------ TTN_081 颤地觉醒

    /// <summary>
    /// 颤地觉醒（TTN_081）：「获取三张4/1的冰虫，其法力值消耗为（1）点。」
    /// 冰虫就是衍生牌 TTN_081t（4/1 野兽，定义本身费用就是 1），往手里加三张；手牌满了少加。
    /// </summary>
    internal static class AwakeningTremors
    {
        internal const int DbfId = 97096;
        internal const int TokenDbfId = 97097;       // TTN_081t
        private const string TokenId = "TTN_081t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b1b78a3f7921）。
        [LeagueCard("TTN_081", 97096, Version = "b1b78a3f7921")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                for (int i = 0; i < 3 && !controller.HandZone.IsFull; i++)
                    Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(TokenId)));
            }) };
        }

        // TTN_081t：4/1 费用 1 的冰虫，白板（数值来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f084f9abf925）。
        [LeagueCard("TTN_081t", 97097, Version = "f084f9abf925")]
        internal static void ConfigureToken(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ WW_806 潜踪群蛇

    /// <summary>
    /// 潜踪群蛇（WW_806）：「召唤两条1/1并具有潜行的蛇。」蛇是衍生牌 WW_806t（潜行来自定义）。
    /// 满场就少召。
    /// </summary>
    internal static class SneakySnakes
    {
        internal const int DbfId = 100171;
        internal const int TokenDbfId = 100185;      // WW_806t
        private const string TokenId = "WW_806t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9e009f29ff1b）。
        [LeagueCard("WW_806", 100171, Version = "9e009f29ff1b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var snake = (Minion)Entity.FromCard(controller, Cards.FromId(TokenId));
                    Generic.SummonBlock(game, snake, -1, null);
                }
            }) };
        }

        // WW_806t：1/1 潜行的蛇，白板（潜行来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a6769e3ca08e）。
        [LeagueCard("WW_806t", 100185, Version = "a6769e3ca08e")]
        internal static void ConfigureToken(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ WW_815 迷失者塞尔杜林

    /// <summary>
    /// 迷失者塞尔杜林（WW_815）：「战吼：如果你的套牌里没有相同的牌，在本回合中获得免疫并攻击所有敌人。」
    /// 「没有相同的牌」按战吼结算时自己牌库里的牌判断（近似：英文文本是「开局的套牌」；
    /// 对局里被洗入或抽走会使口径有差别，见报告），判重的键是卡牌身份
    /// （DeckbuildingRules.HasNoDuplicates：同一张卡的重印也算同一张）。命中就先挂 WW_815e（免疫，
    /// 卡表带「只在本回合」的标记，引擎在回合结束时自动撤掉），再逐个攻击对手的随从和英雄（写法同战刃挑战者）。
    /// </summary>
    internal static class TheldurinTheLost
    {
        internal const int DbfId = 100180;
        internal const int EnchantDbfId = 103446;    // WW_815e
        private const string EnchantId = "WW_815e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d8bbdad06d4c）。
        [LeagueCard("WW_815", 100180, Version = "d8bbdad06d4c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion body)) return;
                if (!DeckbuildingRules.HasNoDuplicates(controller)) return;
                Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, body);
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToArray();
                foreach (var enemy in enemies)
                {
                    if (body.IsDead || body.Zone != controller.BoardZone || body.Untouchable) return;
                    if (enemy.IsDead || (enemy is Minion minion && minion.Zone != controller.Opponent.BoardZone)) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, body, enemy);
                }
            }) };
        }

        // WW_815e：本回合免疫。卡表带 TAG_ONE_TURN_EFFECT，这里再挂一个自己的回合结束触发兜底
        // （写法同冻感舞步），保证附魔在回合结束撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 997a94ef8a66）。
        [LeagueCard("WW_815e", 103446, Version = "997a94ef8a66")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.Immune),
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task } };
        }
    }

    // ------------------------------------------------------------------ CS3_015 挑选配种者（CORE_CS3_015 是它在联赛表里的证件）

    /// <summary>
    /// 挑选配种者（CS3_015 / LEG_CS3_015，两个证件同一张卡）：「战吼：从你的牌库中发现一张野兽牌的复制。」
    /// 选项是牌库里每张不同的野兽牌（按卡牌身份分组，同一张卡的重印也算同一张）；回答后往手里加选中牌的一张复制，原牌留在牌库。
    /// </summary>
    internal static class SelectiveBreeder
    {
        internal const int DbfId = 62698;            // CS3_015
        // LEG_CS3_015

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c266af0d05b4）。
        [LeagueCard("CS3_015", 62698, Version = "c266af0d05b4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「发现」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }
        // LEG_CS3_015 与上一张卡共用行为：转发包装，指纹钉 c266af0d05b4。
        [LeagueCard("LEG_CS3_015", 113351, Version = "c266af0d05b4")]
        internal static void Configure_LEGCS3015(Card card) => Configure(card);

        // 牌库里每张不同的野兽牌出一个选项（按卡牌身份分组：同一张卡的重印也算同一张，DeckbuildingRules.DistinctByIdentity）；
        // 没有野兽就没有选择、什么也不发生。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                DeckbuildingRules.DistinctByIdentity(c, p => p.Card.IsRace(Race.BEAST))
                    .Select(group => group.First()).ToList(),
                Resolve));

        private static void Resolve(IPlayable chosen)
        {
            if (chosen.Controller.HandZone.IsFull) return;
            Generic.AddHandPhase(chosen.Controller, Entity.FromCard(chosen.Controller, chosen.Card));
        }
    }

    // ------------------------------------------------------------------ REV_360 灵魂偷猎者

    /// <summary>
    /// 灵魂偷猎者（REV_360 / CORE_REV_360，两个证件同一张卡）：「战吼：随机召唤一个休眠的灵种。」
    /// 三种灵种随机一种（狐狸/熊/鹿，休眠走引擎现成的 DormantRules：召唤时自动入眠，回合开始跳表）。
    /// 满场不召唤。
    /// </summary>
    internal static class SpiritPoacher
    {
        internal const int DbfId = 78412;            // REV_360
        internal const int CoreDbfId = 118095;       // CORE_REV_360
         // REV_360t
        internal const int BearDbfId = 78408;        // REV_360t1
        // REV_360t2
     // REV_360t4
        internal static readonly string[] WildseedIds = { "REV_360t", "REV_360t1", "REV_360t2" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0956e0b8ab9a）。
        [LeagueCard("REV_360", 78412, Version = "0956e0b8ab9a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                string cardId = WildseedIds[game.Random.Next(WildseedIds.Length)];
                if (!controller.BoardZone.IsFull)
                {
                    var seed = (Minion)Entity.FromCard(controller, Cards.FromId(cardId));
                    Generic.SummonBlock(game, seed, -1, null);
                }
            }) };
        }
        // CORE_REV_360 与上一张卡共用行为：转发包装，指纹钉 0956e0b8ab9a。
        [LeagueCard("CORE_REV_360", 118095, Version = "0956e0b8ab9a")]
        internal static void Configure_COREREV360(Card card) => Configure(card);

        // REV_360t 狐狸灵种：休眠 1 回合，突袭（来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 55c231a78bf6）。
        [LeagueCard("REV_360t", 78406, Version = "55c231a78bf6")]
        internal static void ConfigureFox(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(1, null);
        }

        // REV_360t1 熊灵种：休眠 2 回合，嘲讽（来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 59d5df2ee6b5）。
        [LeagueCard("REV_360t1", 78408, Version = "59d5df2ee6b5")]
        internal static void ConfigureBear(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(2, null);
        }

        // REV_360t2 鹿灵种：休眠 3 回合；唤醒时装备一把 4/2 的鹿角灵弓（REV_360t4）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5379a980d895）。
        [LeagueCard("REV_360t2", 78410, Version = "5379a980d895")]
        internal static void ConfigureStag(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(3, null, onAwaken: new WeaponTask("REV_360t4"));
        }

        // REV_360t4 鹿点巨弓：4/2 武器，白板（数值来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8e3e4990410e）。
        [LeagueCard("REV_360t4", 78502, Version = "8e3e4990410e")]
        internal static void ConfigureWildbow(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ REV_361 野性灵魂

    /// <summary>
    /// 野性灵魂（REV_361 / CORE_REV_361，两个证件同一张卡）：「召唤两个不同的休眠灵种。使你的灵种提前1回合唤醒。」
    /// 三种灵种随机两种（保证不同），召唤后把自己场上全部休眠灵种的休眠计数减 1
    /// （引擎现成的 Accelerate；减到 0 当场唤醒——只差 1 回合的狐狸灵种因此当场醒来，按文本照此办）。
    /// </summary>
    internal static class WildSpirits
    {
        internal const int DbfId = 78416;            // REV_361
        internal const int CoreDbfId = 118096;       // CORE_REV_361

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bb82c87e4b22）。
        [LeagueCard("REV_361", 78416, Version = "bb82c87e4b22")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                int first = game.Random.Next(SpiritPoacher.WildseedIds.Length);
                int second = (first + 1 + game.Random.Next(SpiritPoacher.WildseedIds.Length - 1))
                    % SpiritPoacher.WildseedIds.Length;
                foreach (int index in new[] { first, second })
                {
                    if (controller.BoardZone.IsFull) break;
                    var seed = (Minion)Entity.FromCard(controller,
                        Cards.FromId(SpiritPoacher.WildseedIds[index]));
                    Generic.SummonBlock(game, seed, -1, null);
                }
                foreach (var seed in controller.BoardZone.Where(m => m.IsDormant).ToArray())
                    DormantRules.Accelerate(seed, 1);
            }) };
        }
        // CORE_REV_361 与上一张卡共用行为：转发包装，指纹钉 bb82c87e4b22。
        [LeagueCard("CORE_REV_361", 118096, Version = "bb82c87e4b22")]
        internal static void Configure_COREREV361(Card card) => Configure(card);
    }

    // ------------------------------------------------------------------ MIS_105 折价篓

    /// <summary>
    /// 折价篓（MIS_105）：「奥秘：在你的对手使用一张随从，法术或武器牌后，你抽取其余两种类型的牌各一张。」
    /// AFTER_PLAY_CARD 触发（对手使用任何牌都发，事件源按卡型筛随从/法术/武器），
    /// 走引擎的奥秘封装（触发后奥秘离场揭示，写法同狙击），再从自己牌库里给其余两种类型各随机抽一张
    /// （牌库里没有那种牌就跳过那一种）。
    /// </summary>
    internal static class BargainBin
    {
        internal const int DbfId = 105564;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4de8ccc1466b）。
        [LeagueCard("MIS_105", 105564, Version = "4de8ccc1466b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                // 触发器的 Condition 拿到的是事件源（对手打出的那张牌）。
                Condition = new SelfCondition(played => played.Card.Type == CardType.MINION ||
                    played.Card.Type == CardType.SPELL || played.Card.Type == CardType.WEAPON),
                SingleTask = ComplexTask.Secret(DrawOtherTwo) } };
        }

        // 对手打出的那种类型之外，其余两种各从牌库随机抽一张（事件源作为 target 进任务）。
        private static readonly ISimpleTask DrawOtherTwo = new CustomTask((game, controller, source, target, stack) => {
            if (!(target is IPlayable played)) return;
            var others = played.Card.Type switch
            {
                CardType.MINION => new[] { CardType.SPELL, CardType.WEAPON },
                CardType.SPELL => new[] { CardType.MINION, CardType.WEAPON },
                _ => new[] { CardType.MINION, CardType.SPELL },
            };
            foreach (CardType type in others)
            {
                var pool = controller.DeckZone.Where(p => p.Card.Type == type).ToArray();
                if (pool.Length > 0)
                    Generic.Draw(controller, pool[game.Random.Next(pool.Length)]);
            }
        });
    }

    // ------------------------------------------------------------------ TOY_353 拼布好朋友

    /// <summary>
    /// 拼布好朋友（TOY_353）：「获取全部3种动物伙伴，其法力值消耗减少（1）点。」
    /// 动物伙伴是引擎自带的 NEW1_032/033/034（米莎/穆克拉的伙伴/霍弗），各往手里加一张并挂 TOY_353e（-1 费）；
    /// 手牌满了少拿。
    /// </summary>
    internal static class PatchworkPals
    {
        internal const int DbfId = 103153;
        internal const int EnchantDbfId = 103651;    // TOY_353e
        private const string EnchantId = "TOY_353e";
        internal static readonly string[] CompanionIds = { "NEW1_032", "NEW1_033", "NEW1_034" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4ea003ee27cf）。
        [LeagueCard("TOY_353", 103153, Version = "4ea003ee27cf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                var enchant = Cards.FromId(EnchantId);
                foreach (string cardId in CompanionIds)
                {
                    if (controller.HandZone.IsFull) break;
                    var copy = Entity.FromCard(controller, Cards.FromId(cardId));
                    Generic.AddHandPhase(controller, copy);
                    if (copy.Zone == controller.HandZone)
                        Generic.AddEnchantmentBlock(game, enchant, creator, copy);
                }
            }) };
        }

        // TOY_353e：费用减少（1）点。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d734bd3c52f2）。
        [LeagueCard("TOY_353e", 103651, Version = "d734bd3c52f2")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(-1)) };
        }
    }

    // ------------------------------------------------------------------ NX2_013 尸蜂大军！！！

    /// <summary>
    /// 尸蜂大军！！！（NX2_013）：「奥秘：在你的对手使用一张随从牌后，召唤四只1/1的尸蜂攻击它。」
    /// AFTER_PLAY_MINION 触发（写法同狙击），走奥秘封装；先照格子里限定的只数召唤尸蜂（NX2_013t），
    /// 再让活着的蜂逐个攻击落地的随从（写法同战刃挑战者）；目标死透就停。
    /// 强化僵尸蜂群（NX2_013t2）同一段行为，蜂换成 2/2 的 NX2_013t3。
    /// </summary>
    internal static class Zombeees
    {
        internal const int DbfId = 86567;            // NX2_013
    // NX2_013t2
         // NX2_013t
      // NX2_013t3

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b078ba92c774）。
        [LeagueCard("NX2_013", 86567, Version = "b078ba92c774")]
        internal static void Configure(Card card) => ConfigureSecret(card, "NX2_013t");

        // NX2_013t2 强化版：同一段行为，蜂是 2/2 的 NX2_013t3。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 51a9363e330e）。
        [LeagueCard("NX2_013t2", 87910, Version = "51a9363e330e")]
        internal static void ConfigureImproved(Card card) => ConfigureSecret(card, "NX2_013t3");

        private static void ConfigureSecret(Card card, string beeId)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.EVENT_SOURCE, SelfCondition.IsStillInPlay),
                    new FlagTask(true, ComplexTask.Secret(SummonAndAttack(beeId)))) } };
        }

        private static ISimpleTask SummonAndAttack(string beeId) => new CustomTask((game, controller, source, target, stack) => {
            // 事件源（对手打出的随从）作为 target 进任务。
            if (!(target is Minion enemy) || enemy.Zone != enemy.Controller.BoardZone) return;
            var bees = new List<Minion>(4);
            for (int i = 0; i < 4 && !controller.BoardZone.IsFull; i++)
            {
                var bee = (Minion)Entity.FromCard(controller, Cards.FromId(beeId));
                Generic.SummonBlock(game, bee, -1, null);
                if (bee.Zone != controller.BoardZone) break;
                bees.Add(bee);
            }
            foreach (var bee in bees)
            {
                if (enemy.IsDead || enemy.Zone != enemy.Controller.BoardZone) break;
                if (bee.Zone != controller.BoardZone || bee.IsDead) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, bee, enemy);
            }
        });

        // NX2_013t：1/1 尸蜂，白板。NX2_013t3：2/2 尸蜂，白板。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2ffda6ca639e）。
        [LeagueCard("NX2_013t", 87277, Version = "2ffda6ca639e")]
        internal static void ConfigureBee(Card card) => card.Implemented = true;
        // NX2_013t3 与上一张卡共用行为：转发包装，指纹钉 a26538be389e。
        [LeagueCard("NX2_013t3", 87911, Version = "a26538be389e")]
        internal static void Configure_NX2013t3(Card card) => ConfigureBee(card);
    }

    // ------------------------------------------------------------------ BT_214 兽王莱欧洛克斯

    /// <summary>
    /// 兽王莱欧洛克斯（BT_214）：「战吼：从你的手牌中召唤三只野兽。」
    /// 从手牌里的野兽随机抽三只（有啥召唤啥，少的三只以内照召），实体从手牌挪到战场（引擎的召唤正路）。
    /// </summary>
    internal static class BeastmasterLeoroxx
    {
        internal const int DbfId = 56758;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a7da28bde426）。
        [LeagueCard("BT_214", 56758, Version = "a7da28bde426")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var beasts = controller.HandZone.Where(p => p.Card.IsRace(Race.BEAST)).ToList();
                for (int i = 0; i < 3 && beasts.Count > 0 && !controller.BoardZone.IsFull; i++)
                {
                    var beast = (Minion)beasts[game.Random.Next(beasts.Count)];
                    beasts.Remove(beast);
                    // Zone.Add 不把实体从上一个区域挪走：先从手牌里移出，再召唤。
                    controller.HandZone.Remove(beast);
                    Generic.SummonBlock(game, beast, -1, null);
                }
            }) };
        }
    }

    // ------------------------------------------------------------------ CORE_DED_009 狗狗饼干

    /// <summary>
    /// 狗狗饼干（CORE_DED_009）：「可交易 使一个随从获得+2/+3。在你交易此牌后，使一个友方随从获得突袭。」
    /// 可交易是引擎现成的交换选项（TradeCardTask）；+2/+3 走效果系统的两张效果（沉默可抹掉）。
    /// 「在你交易此牌后」是引擎的交易后触发（Actions/TradeRules.cs，出处是 Tradeable 页备注：交易走完以后
    /// 被交易的实体带着附魔回牌库）：交易走完，被交易的饼干在牌库里跑自己的任务，给一个友方随从突袭——
    /// 「一个」按随机读（Doggie Biscuit 页 2026-12-13 下载读过，页面没有 Notes，卡面的机制标签里带着 Random）。
    /// 突袭是 SET 的效果（ADD 到不了 HasRush），刚进场的随从当场醒来（效果系统对突袭的既有处理：
    /// IsExhausted 放开、AttackableByRush 打开）；场上没有友方随从就什么都不发生。
    /// </summary>
    internal static class DoggieBiscuit
    {
        internal const int DbfId = 102192;

        // 交易后的突袭：随机的友方随从获得突袭；被交易的饼干自己这时在牌库里。
        private static readonly ISimpleTask RushAFriendly = new CustomTask((game, controller, source, target, stack) => {
            var minions = controller.BoardZone.Interactable.ToArray();
            if (minions.Length == 0) return;
            new Effect(GameTag.RUSH, EffectOperator.SET, 1).ApplyTo(minions[game.Random.Next(minions.Length)]);
        });

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f7bfb03e3859）。
        [LeagueCard("CORE_DED_009", 102192, Version = "f7bfb03e3859")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                Effects.Attack_N(2).ApplyTo(minion);
                Effects.Health_N(3).ApplyTo(minion);
            }) };
            card.AfterTradeTask = RushAFriendly;
        }
    }

    // ------------------------------------------------------------------ CORE_REV_363 阿拉隆

    /// <summary>
    /// 阿拉隆（CORE_REV_363）：「战吼：召唤每种休眠灵种各一个。」狐狸、熊、鹿各一只，
    /// 灵种照常入眠（各自的休眠回合数不变）；满场就少召。
    /// </summary>
    internal static class Aralon
    {
        internal const int DbfId = 118098;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 395763c25f09）。
        [LeagueCard("CORE_REV_363", 118098, Version = "395763c25f09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                foreach (string cardId in SpiritPoacher.WildseedIds)
                {
                    if (controller.BoardZone.IsFull) break;
                    var seed = (Minion)Entity.FromCard(controller, Cards.FromId(cardId));
                    Generic.SummonBlock(game, seed, -1, null);
                }
            }) };
        }
    }

    // ------------------------------------------------------------------ ETC_208 荆棘谷之心

    /// <summary>
    /// 荆棘谷之心（ETC_208）：「可交易 复活所有法力值消耗大于或等于（5）点的友方野兽。」
    /// 可交易是引擎现成的交换选项。复活按墓地里的死亡先后逐只召唤复制；满场就少复活。
    /// </summary>
    internal static class StranglethornHeart
    {
        internal const int DbfId = 97363;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5c5d47e7da10）。
        [LeagueCard("ETC_208", 97363, Version = "5c5d47e7da10")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var dead = controller.GraveyardZone.Where(p => p is Minion && p.Card.IsRace(Race.BEAST)
                    && p.Card.Cost >= 5).ToArray();
                foreach (var corpse in dead)
                {
                    if (controller.BoardZone.IsFull) break;
                    var minion = (Minion)Entity.FromCard(controller, corpse.Card);
                    Generic.SummonBlock(game, minion, -1, null);
                }
            }) };
        }
    }

    // ------------------------------------------------------------------ NX2_014 坠饰追踪者

    /// <summary>
    /// 坠饰追踪者（NX2_014）：「战吼：抽一张法力值消耗为（1）的法术牌。」
    /// 从牌库里随机抽一张费用 1 的法术；牌库里没有就不抽（本回合牌库空了就吃疲劳的口径不适用：没有就是什么也不发生）。
    /// </summary>
    internal static class TrinketTracker
    {
        internal const int DbfId = 86570;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a279c705a2f7）。
        [LeagueCard("NX2_014", 86570, Version = "a279c705a2f7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var spells = controller.DeckZone.Where(p => p.Card.Type == CardType.SPELL && p.Card.Cost == 1).ToArray();
                if (spells.Length > 0)
                    Generic.Draw(controller, spells[game.Random.Next(spells.Length)]);
            }) };
        }
    }
}
