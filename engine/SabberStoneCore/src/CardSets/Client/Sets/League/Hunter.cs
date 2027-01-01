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
    internal static partial class Birdwatching
    {
        internal const int DbfId = 106574;
        internal const int EnchantDbfId = 114951;    // VAC_408e
        private const string EnchantId = "VAC_408e";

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
    }

    // ------------------------------------------------------------------ VAC_409 鹦鹉乐园

    /// <summary>
    /// 鹦鹉乐园（VAC_409）：地标。「你的下一张战吼随从牌的法力值消耗减少（1）点。
    /// 在你使用一张战吼随从牌后，重新开启本地标。」
    /// 激活时把 VAC_409e 挂在地标自己身上：附魔带一个手牌光环（战吼随从牌 -1 费）和一个
    /// AFTER_PLAY_CARD 触发（自己打出战吼随从后撤掉附魔并把地标重新开启，写法同 TTN_450e 的撤附魔）。
    /// 费用在打出时先按减过的费用支付，触发在整次使用结算完之后才跑，所以顺序是对的。
    /// </summary>
    internal static partial class ParrotSanctuary
    {
        internal const int DbfId = 106576;
        internal const int EnchantDbfId = 114950;    // VAC_409e
        private const string EnchantId = "VAC_409e";

        private static readonly SelfCondition BattlecryMinionCard =
            new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card[GameTag.BATTLECRY] == 1);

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
    internal static partial class Serpentbloom
    {
        internal const int DbfId = 63334;
        internal const int EnchantDbfId = 63692;     // WC_007e
        private const string EnchantId = "WC_007e";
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
    internal static partial class HopeOfQuelThalas
    {
        internal const int DbfId = 84400;
        internal const int EnchantDbfId = 84401;     // RLK_828e
        private const string EnchantId = "RLK_828e";
    }

    // ------------------------------------------------------------------ SW_460 集群撕咬

    /// <summary>
    /// 集群撕咬（SW_460）：「选择一个敌方随从，使你的所有随从攻击该随从，并将死亡的友方随从移回你的手牌。」
    /// 逐个对自己的随从走引擎的攻击（写法同战刃挑战者）；目标死透或随从死透就停。
    /// 攻击全部结算完后把死掉的攻手按死亡先后移回手牌（Generic.ReturnToHandBlock，写法同死亡使者萨鲁法尔）；
    /// 手牌满了回不去的就留在墓地。
    /// </summary>
    internal static partial class DevouringSwarm
    {
        internal const int DbfId = 65044;
    }

    // ------------------------------------------------------------------ TTN_078 神话观测者

    /// <summary>
    /// 神话观测者（TTN_078）：「在你召唤一个攻击力高于本随从的随从后，使所有友方随从获得+1攻击力。」
    /// AFTER_SUMMON 触发（TriggerSource.FRIENDLY 是自己的召唤），条件比较事件源和自己的当前攻击力；
    /// 命中就给全部友方随从挂 TTN_078e。休眠随从的触发器引擎本来就停着，唤醒后照常生效。
    /// </summary>
    internal static partial class ObserverOfMyths
    {
        internal const int DbfId = 97047;
        internal const int EnchantDbfId = 97048;     // TTN_078e
        private const string EnchantId = "TTN_078e";
    }

    // ------------------------------------------------------------------ TTN_081 颤地觉醒

    /// <summary>
    /// 颤地觉醒（TTN_081）：「获取三张4/1的冰虫，其法力值消耗为（1）点。」
    /// 冰虫就是衍生牌 TTN_081t（4/1 野兽，定义本身费用就是 1），往手里加三张；手牌满了少加。
    /// </summary>
    internal static partial class AwakeningTremors
    {
        internal const int DbfId = 97096;
        internal const int TokenDbfId = 97097;       // TTN_081t
        private const string TokenId = "TTN_081t";
    }

    // ------------------------------------------------------------------ WW_806 潜踪群蛇

    /// <summary>
    /// 潜踪群蛇（WW_806）：「召唤两条1/1并具有潜行的蛇。」蛇是衍生牌 WW_806t（潜行来自定义）。
    /// 满场就少召。
    /// </summary>
    internal static partial class SneakySnakes
    {
        internal const int DbfId = 100171;
        internal const int TokenDbfId = 100185;      // WW_806t
        private const string TokenId = "WW_806t";
    }

    // ------------------------------------------------------------------ WW_815 迷失者塞尔杜林

    /// <summary>
    /// 迷失者塞尔杜林（WW_815）：「战吼：如果你的套牌里没有相同的牌，在本回合中获得免疫并攻击所有敌人。」
    /// 「没有相同的牌」按战吼结算时自己牌库里的牌判断（近似：英文文本是「开局的套牌」；
    /// 对局里被洗入或抽走会使口径有差别，见报告），判重的键是卡牌身份
    /// （DeckbuildingRules.HasNoDuplicates：同一张卡的重印也算同一张）。命中就先挂 WW_815e（免疫，
    /// 卡表带「只在本回合」的标记，引擎在回合结束时自动撤掉），再逐个攻击对手的随从和英雄（写法同战刃挑战者）。
    /// </summary>
    internal static partial class TheldurinTheLost
    {
        internal const int DbfId = 100180;
        internal const int EnchantDbfId = 103446;    // WW_815e
        private const string EnchantId = "WW_815e";
    }

    // ------------------------------------------------------------------ CS3_015 挑选配种者（CORE_CS3_015 是它在联赛表里的证件）

    /// <summary>
    /// 挑选配种者（CS3_015 / LEG_CS3_015，两个证件同一张卡）：「战吼：从你的牌库中发现一张野兽牌的复制。」
    /// 选项是牌库里每张不同的野兽牌（按卡牌身份分组，同一张卡的重印也算同一张）；回答后往手里加选中牌的一张复制，原牌留在牌库。
    /// </summary>
    internal static partial class SelectiveBreeder
    {
        internal const int DbfId = 62698;            // CS3_015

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
    internal static partial class SpiritPoacher
    {
        internal const int DbfId = 78412;            // REV_360
        internal const int CoreDbfId = 118095;       // CORE_REV_360
         // REV_360t
        internal const int BearDbfId = 78408;        // REV_360t1
        // REV_360t2
     // REV_360t4
        internal static readonly string[] WildseedIds = { "REV_360t", "REV_360t1", "REV_360t2" };
    }

    // ------------------------------------------------------------------ REV_361 野性灵魂

    /// <summary>
    /// 野性灵魂（REV_361 / CORE_REV_361，两个证件同一张卡）：「召唤两个不同的休眠灵种。使你的灵种提前1回合唤醒。」
    /// 三种灵种随机两种（保证不同），召唤后把自己场上全部休眠灵种的休眠计数减 1
    /// （引擎现成的 Accelerate；减到 0 当场唤醒——只差 1 回合的狐狸灵种因此当场醒来，按文本照此办）。
    /// </summary>
    internal static partial class WildSpirits
    {
        internal const int DbfId = 78416;            // REV_361
        internal const int CoreDbfId = 118096;       // CORE_REV_361
    }

    // ------------------------------------------------------------------ MIS_105 折价篓

    /// <summary>
    /// 折价篓（MIS_105）：「奥秘：在你的对手使用一张随从，法术或武器牌后，你抽取其余两种类型的牌各一张。」
    /// AFTER_PLAY_CARD 触发（对手使用任何牌都发，事件源按卡型筛随从/法术/武器），
    /// 走引擎的奥秘封装（触发后奥秘离场揭示，写法同狙击），再从自己牌库里给其余两种类型各随机抽一张
    /// （牌库里没有那种牌就跳过那一种）。
    /// </summary>
    internal static partial class BargainBin
    {
        internal const int DbfId = 105564;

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
    internal static partial class PatchworkPals
    {
        internal const int DbfId = 103153;
        internal const int EnchantDbfId = 103651;    // TOY_353e
        private const string EnchantId = "TOY_353e";
        internal static readonly string[] CompanionIds = { "NEW1_032", "NEW1_033", "NEW1_034" };
    }

    // ------------------------------------------------------------------ NX2_013 尸蜂大军！！！

    /// <summary>
    /// 尸蜂大军！！！（NX2_013）：「奥秘：在你的对手使用一张随从牌后，召唤四只1/1的尸蜂攻击它。」
    /// AFTER_PLAY_MINION 触发（写法同狙击），走奥秘封装；先照格子里限定的只数召唤尸蜂（NX2_013t），
    /// 再让活着的蜂逐个攻击落地的随从（写法同战刃挑战者）；目标死透就停。
    /// 强化僵尸蜂群（NX2_013t2）同一段行为，蜂换成 2/2 的 NX2_013t3。
    /// </summary>
    internal static partial class Zombeees
    {
        internal const int DbfId = 86567;            // NX2_013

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
    }

    // ------------------------------------------------------------------ BT_214 兽王莱欧洛克斯

    /// <summary>
    /// 兽王莱欧洛克斯（BT_214）：「战吼：从你的手牌中召唤三只野兽。」
    /// 从手牌里的野兽随机抽三只（有啥召唤啥，少的三只以内照召），实体从手牌挪到战场（引擎的召唤正路）。
    /// </summary>
    internal static partial class BeastmasterLeoroxx
    {
        internal const int DbfId = 56758;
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
    internal static partial class DoggieBiscuit
    {
        internal const int DbfId = 102192;

        // 交易后的突袭：随机的友方随从获得突袭；被交易的饼干自己这时在牌库里。
        private static readonly ISimpleTask RushAFriendly = new CustomTask((game, controller, source, target, stack) => {
            var minions = controller.BoardZone.Interactable.ToArray();
            if (minions.Length == 0) return;
            new Effect(GameTag.RUSH, EffectOperator.SET, 1).ApplyTo(minions[game.Random.Next(minions.Length)]);
        });
    }

    // ------------------------------------------------------------------ CORE_REV_363 阿拉隆

    /// <summary>
    /// 阿拉隆（CORE_REV_363）：「战吼：召唤每种休眠灵种各一个。」狐狸、熊、鹿各一只，
    /// 灵种照常入眠（各自的休眠回合数不变）；满场就少召。
    /// </summary>
    internal static partial class Aralon
    {
        internal const int DbfId = 118098;
    }

    // ------------------------------------------------------------------ ETC_208 荆棘谷之心

    /// <summary>
    /// 荆棘谷之心（ETC_208）：「可交易 复活所有法力值消耗大于或等于（5）点的友方野兽。」
    /// 可交易是引擎现成的交换选项。复活按墓地里的死亡先后逐只召唤复制；满场就少复活。
    /// </summary>
    internal static partial class StranglethornHeart
    {
        internal const int DbfId = 97363;
    }

    // ------------------------------------------------------------------ NX2_014 坠饰追踪者

    /// <summary>
    /// 坠饰追踪者（NX2_014）：「战吼：抽一张法力值消耗为（1）的法术牌。」
    /// 从牌库里随机抽一张费用 1 的法术；牌库里没有就不抽（本回合牌库空了就吃疲劳的口径不适用：没有就是什么也不发生）。
    /// </summary>
    internal static partial class TrinketTracker
    {
        internal const int DbfId = 86570;
    }
}
