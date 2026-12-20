using System;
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
    /// 死亡骑士这一批（batch-18-deathknight）。一卡一个类，登记在 LeagueCards.Apply 末尾；
    /// 残骸走引擎现成的 CorpseRules（Available / TrySpend / Gain），对局要用 EnableCorpses = true 才有残骸。
    /// </summary>

    // ------------------------------------------------------------------ JAM_006 冻感舞步

    /// <summary>
    /// 冻感舞步（JAM_006）：「下个回合，敌方随从牌的法力值消耗增加（5）点。」
    /// 打出时给施法者的英雄挂上附魔 JAM_006e：它带一个 OP_HAND 光环（对手手牌里的随从牌 +5 费），
    /// 到对手这个回合结束时（OwnerCondition 排除施法者自己的回合）撤掉附魔。
    /// </summary>
    internal static class ColdFeet
    {
        internal const int DbfId = 98390;
        internal const int EnchantDbfId = 98391;     // JAM_006e
        private const string EnchantId = "JAM_006e";

        private static readonly SelfCondition OnlyMinions = new SelfCondition(p => p is Minion);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cf52902a16a5）。
        [LeagueCard("JAM_006", 98390, Version = "cf52902a16a5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, controller.Hero)) };
        }

        // JAM_006e：对手手牌里的随从牌 +5 费；对手回合结束即撤。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 eed49c574116）。
        [LeagueCard("JAM_006e", 98391, Version = "eed49c574116")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5)) { Condition = OnlyMinions },
                Trigger = new Trigger(TriggerType.TURN_END) {
                    EitherTurn = true,
                    OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Game.CurrentPlayer != e.Controller),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }

    // ------------------------------------------------------------------ DEEP_017 采矿事故

    /// <summary>
    /// 采矿事故（DEEP_017）：「召唤两个白银之手新兵并具有“亡语：召唤一个1/1的脆弱的食尸鬼”。」
    /// 亡语在附魔 DEEP_017e 上，食尸鬼用卡表里的 HERO_11bpt（1/1 冲锋，回合结束时死亡）；
    /// 新兵用 CS2_101t（自带定义就是 1/1）。战场满了就不召唤（剩一个格子只召唤一个）：
    /// Generic.SummonBlock 自己不查场满，硬召唤会抛 ZoneException（2026-12-12 扫描死亡骑士牌表，种子 192）。
    /// </summary>
    internal static class MiningCasualties
    {
        internal const int DbfId = 102418;
        internal const int EnchantDbfId = 102420;    // DEEP_017e
        private const string EnchantId = "DEEP_017e";
        internal const string RecruitId = "CS2_101t";
        internal const int RecruitDbfId = 1652;      // CS2_101t，定义在自带文件里（1/1）

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b5d3ece4a5a8）。
        [LeagueCard("DEEP_017", 102418, Version = "b5d3ece4a5a8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var recruit = (Minion)Entity.FromCard(controller, Cards.FromId(RecruitId));
                    Generic.SummonBlock(game, recruit, -1, null);
                    if (recruit.Zone == controller.BoardZone)
                        Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), creator, recruit);
                }
            }) };
        }

        // DEEP_017e：亡语召唤 1/1 冲锋的脆弱的食尸鬼（HERO_11bpt，回合结束时死亡）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 af4cfb518b74）。
        [LeagueCard("DEEP_017e", 102420, Version = "af4cfb518b74")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new SummonTask("HERO_11bpt") };
        }

        // CS2_101t：白银之手新兵，白板（定义来自自带文件）。
        internal static void ConfigureRecruit(Card card) => card.Implemented = true;
    }

    // HERO_11bpt（脆弱的食尸鬼）、HERO_11bp（食尸鬼冲锋，死骑英雄技能）、HERO_11（巫妖王）
    // 引擎里已有登记和行为了（ClassHeroes.cs、TowerofGhouls.cs），这一批不重复登记；
    // 冒烟局里用 HERO_11 开局、技能召唤的食尸鬼走的就是它们。

    // ------------------------------------------------------------------ LEG_RLK_071 帕奇维克

    /// <summary>
    /// 帕奇维克（LEG_RLK_071）：「战吼：随机消灭你对手手牌、牌库和战场上的各一个随从。」
    /// 三个区各自随机挑一个随从消灭；区里没有随从就跳过那一段。
    /// </summary>
    internal static class Patchwerk
    {
        internal const int DbfId = 113199;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 75ba9c7b5138）。
        [LeagueCard("LEG_RLK_071", 113199, Version = "75ba9c7b5138")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var creator = (IPlayable)source;
                var opponent = controller.Opponent;
                var board = opponent.BoardZone.Interactable;
                if (board.Length > 0)
                    board[game.Random.Next(board.Length)].Destroy();
                var hand = opponent.HandZone.Where(p => p is Minion).ToArray();
                if (hand.Length > 0)
                    Generic.DestroyCardBlock(opponent, hand[game.Random.Next(hand.Length)]);
                var deck = opponent.DeckZone.Where(p => p is Minion).ToArray();
                if (deck.Length > 0)
                    Generic.DestroyCardBlock(opponent, deck[game.Random.Next(deck.Length)]);
            }) };
        }
    }

    // ------------------------------------------------------------------ TOY_826 绝望线缕

    /// <summary>
    /// 绝望线缕（TOY_826）：「使所有随从获得“亡语：对所有随从造成1点伤害。”」
    /// 双方战场上的随从都挂 TOY_826e（附魔亡语由引擎在附魔移除时结算，写法同 CS2_038e 那一类）。
    /// </summary>
    internal static class ThreadsOfDespair
    {
        internal const int DbfId = 104635;
        internal const int EnchantDbfId = 104644;    // TOY_826e
        private const string EnchantId = "TOY_826e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e918bf03b8f）。
        [LeagueCard("TOY_826", 104635, Version = "1e918bf03b8f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(EnchantId, EntityType.ALLMINIONS) };
        }

        // TOY_826e：亡语对所有随从造成 1 点伤害（结算时亡语随从已经在墓地，ALLMINIONS 是剩下的全部）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 07afde2d5ea5）。
        [LeagueCard("TOY_826e", 104644, Version = "07afde2d5ea5")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.ALLMINIONS) };
        }
    }

    // ------------------------------------------------------------------ LEG_RLK_715 符文熔铸

    /// <summary>
    /// 符文熔铸（LEG_RLK_715）：「抽一张武器牌。消耗一份残骸，使其法力值消耗减少（1）点。」
    /// 牌库里随机抽一张武器牌；残骸够就花一份，把抽到的那张的费用减 1（走实体自己的 Cost 设置）。
    /// 没有武器牌什么都不发生；没有残骸就只抽不降。
    /// </summary>
    internal static class Runeforging
    {
        internal const int DbfId = 113188;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7662da70aded）。
        [LeagueCard("LEG_RLK_715", 113188, Version = "7662da70aded")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var weapons = controller.DeckZone.Where(p => p.Card.Type == CardType.WEAPON).ToArray();
                if (weapons.Length == 0) return;
                var weapon = weapons[game.Random.Next(weapons.Length)];
                Generic.Draw(controller, weapon);
                if (!CorpseRules.TrySpend(controller, 1, (IPlayable)source)) return;
                weapon.Cost = Math.Max(0, weapon.Cost - 1);
            }) };
        }
    }

    // ------------------------------------------------------------------ RLK_051 吸血鬼之血

    /// <summary>
    /// 吸血鬼之血（RLK_051）：「使你的英雄获得+5生命值。消耗3份残骸，多获得5点并抽一张牌。」
    /// 先挂 RLK_051e（生命值 +5）；残骸够 3 份就花掉，再挂一次并抽一张。
    /// </summary>
    internal static class VampiricBlood
    {
        internal const int DbfId = 78345;
        internal const int EnchantDbfId = 114580;    // RLK_051e
        private const string EnchantId = "RLK_051e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 41e487befa96）。
        [LeagueCard("RLK_051", 78345, Version = "41e487befa96")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask(EnchantId, EntityType.HERO),
                new CustomTask((game, controller, source, target, stack) => {
                    if (!CorpseRules.TrySpend(controller, 3, (IPlayable)source)) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, controller.Hero);
                    new DrawTask(1).Process(game, controller, source, target, stack);
                })) };
        }

        // RLK_051e：生命值提高（+5）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a45c852d9ee0）。
        [LeagueCard("RLK_051e", 114580, Version = "a45c852d9ee0")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(5)) };
        }
    }

    // ------------------------------------------------------------------ NX2_036 构造区

    /// <summary>
    /// 构造区（NX2_036）：地标，「消灭一个友方随从，召唤一个4/5并具有突袭的亡灵。」
    /// 激活目标限定友方随从；先销毁目标并当场结算死亡空出格子，再召唤 NX2_036t。
    /// 召唤物的数值跟卡表定义（HearthstoneJSON 里 NX2_036t 是 5/5，卡面文本写 4/5，以定义为准，差异已记录）。
    /// </summary>
    internal static class ConstructQuarter
    {
        internal const int DbfId = 87326;
        internal const int TokenDbfId = 87327;       // NX2_036t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 883129109431）。
        [LeagueCard("NX2_036", 87326, Version = "883129109431")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.Minion,
                TargetCondition = (c, t) => t.Controller == c && t is Minion,
                Task = new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion) || minion.Zone != controller.BoardZone) return;
                    minion.Destroy();
                    // 满场时也要能激活：销毁当场结算，空出的格子马上给召唤物用。
                    game.DeathProcessingAndAuraUpdate();
                    new SummonTask("NX2_036t").Process(game, controller, source, target, stack);
                }) } };
        }

        // NX2_036t：突袭亡灵，白板（数值来自定义）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8da7816e76a0）。
        [LeagueCard("NX2_036t", 87327, Version = "8da7816e76a0")]
        internal static void ConfigureToken(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ VAC_437 扣子

    /// <summary>
    /// 扣子（VAC_437）：「萨满祭司游客 战吼：抽取每个派系的法术牌各一张。」
    /// 把牌库里的法术按派系（SPELL_SCHOOL）分组，每个派系随机抽一张；牌库里没有法术就不抽。
    /// 游客是构筑限制，对局里没有行为。
    /// </summary>
    internal static class Buttons
    {
        internal const int DbfId = 107926;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 337789c03205）。
        [LeagueCard("VAC_437", 107926, Version = "337789c03205")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var bySchool = controller.DeckZone.Where(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] != 0)
                    .GroupBy(p => p.Card[GameTag.SPELL_SCHOOL]);
                foreach (var group in bySchool)
                    Generic.Draw(controller, group.ElementAt(game.Random.Next(group.Count())));
            }) };
        }
    }

    // ------------------------------------------------------------------ LEG_RLK_125 湮灭

    /// <summary>
    /// 湮灭（LEG_RLK_125）：「消灭一个随从。对你的英雄造成3点伤害。」
    /// 不吃法术强度（卡表机制 ImmuneToSpellpower），伤害照打 3。
    /// </summary>
    internal static class Obliterate
    {
        internal const int DbfId = 113196;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 074ecd8f4a60）。
        [LeagueCard("LEG_RLK_125", 113196, Version = "074ecd8f4a60")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new DestroyTask(EntityType.TARGET),
                new DamageTask(3, EntityType.HERO)) };
        }
    }

    // ------------------------------------------------------------------ LEG_RLK_082 死亡使者萨鲁法尔

    /// <summary>
    /// 死亡使者萨鲁法尔（LEG_RLK_082）：「嘲讽。亡语：将本随从移回你的手牌，且本牌消耗生命值，而非法力值。」
    /// 移回手牌走 Generic.ReturnToHandBlock；「费用改用生命值支付」用引擎现成的
    /// AuraEffects.CARD_COSTS_HEALTH（CostRules.Quote 里认的实体级支付方式，写法同 AdaptiveEffect 补 AuraEffects 的路子）。
    /// 手牌满了回不去，就没有后者。
    /// </summary>
    internal static class DeathbringerSaurfang
    {
        internal const int DbfId = 130593;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8b212c9f255a）。
        [LeagueCard("LEG_RLK_082", 130593, Version = "8b212c9f255a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion minion)) return;
                if (!Generic.ReturnToHandBlock(controller, minion)) return;
                minion.AuraEffects ??= new AuraEffects(CardType.MINION);
                minion.AuraEffects[GameTag.CARD_COSTS_HEALTH] = 1;
            }) };
        }
    }

    // ------------------------------------------------------------------ RLK_018 凋零打击

    /// <summary>
    /// 凋零打击（RLK_018）：「对一个随从造成3点伤害。如果该随从死亡，召唤一个2/2并具有突袭的僵尸。」
    /// 伤害吃法术强度；目标死透了（IsDead）才召唤 RLK_018t。
    /// </summary>
    internal static class PlagueStrike
    {
        internal const int DbfId = 78320;
        internal const int TokenDbfId = 94902;       // RLK_018t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c0ba851ded1e）。
        [LeagueCard("RLK_018", 78320, Version = "c0ba851ded1e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new DamageTask(3, EntityType.TARGET, true),
                new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion) || !minion.IsDead) return;
                    new SummonTask("RLK_018t").Process(game, controller, source, target, stack);
                })) };
        }

        // RLK_018t：2/2 突袭的僵尸，白板。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1503d54ff626）。
        [LeagueCard("RLK_018t", 94902, Version = "1503d54ff626")]
        internal static void ConfigureToken(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ RLK_035 邪爆

    /// <summary>
    /// 邪爆（RLK_035）：「引爆一份残骸，对所有随从造成1点伤害。如果有随从存活，重复此效果。」
    /// 伤害吃法术强度（文本里的 $1）。每轮：残骸够、场上有还没死透的随从，才花一份残骸打全场 1 点；
    /// 死亡统一到法术整条链结束时结算（写法同多米诺效应），循环里的“存活”按伤口（IsDead）判。
    /// 200 轮封顶，防无穷（残骸本身有限，正常到不了）。
    /// </summary>
    internal static class CorpseExplosion
    {
        internal const int DbfId = 78333;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a57719547ff2）。
        [LeagueCard("RLK_035", 78333, Version = "a57719547ff2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                for (int round = 0; round < 200; round++)
                {
                    var targets = game.Player1.BoardZone.Interactable.Concat(game.Player2.BoardZone.Interactable)
                        .Where(m => !m.IsDead).ToArray();
                    if (targets.Length == 0 || CorpseRules.Available(controller) < 1) return;
                    CorpseRules.TrySpend(controller, 1, (IPlayable)source);
                    foreach (var minion in targets)
                        context.Damage(minion.Id, 1, spellDamage: true);
                }
            }) };
        }
    }

    // ------------------------------------------------------------------ RLK_516 碎骨手斧

    /// <summary>
    /// 碎骨手斧（RLK_516）：「在你的英雄攻击随从后，对敌方英雄造成2点伤害。」
    /// 武器上挂 AFTER_ATTACK 触发（TriggerSource.HERO 是自己英雄的攻击），
    /// Condition 判这次攻击的目标是随从（写法同 Finja）。
    /// </summary>
    internal static class BoneBreaker
    {
        internal const int DbfId = 82067;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9135d1e93778）。
        [LeagueCard("RLK_516", 82067, Version = "9135d1e93778")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.HERO,
                Condition = new SelfCondition(source => source.Game.CurrentEventData?.EventTarget is Minion),
                SingleTask = new DamageTask(2, EntityType.OP_HERO)
            } };
        }
    }

    // ------------------------------------------------------------------ RLK_706 亚历山德罗斯·莫格莱尼

    /// <summary>
    /// 亚历山德罗斯·莫格莱尼（RLK_706）：「战吼：在本局对战的剩余时间内，在你的回合结束时，
    /// 对你的对手造成3点伤害。」触发器挂在英雄身上（英雄整局都在场，死了英雄对局也就完了），
    /// 战吼时用引擎的 Trigger.Activate 现场激活，不放在 Power.Trigger 里（否则随从一死触发器就没了）。
    /// EitherTurn 默认 false：只有自己回合结束才触发。
    /// 英雄身上已经挂着一个触发时，这一个按附属触发挂上去（写法同图腾的印记）：两张莫格莱尼，或者时光领主迪奥斯让战吼触发两次
    /// （2026-12-13 的 39,060 局里有 79 局死在这里：「already has an activated trigger」）。
    /// </summary>
    internal static class AlexandrosMograine
    {
        internal const int DbfId = 80644;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
                new Trigger(TriggerType.TURN_END) { SingleTask = new DamageTask(3, EntityType.OP_HERO) }
                    .Activate(controller.Hero, asAncillary: controller.Hero.ActivatedTrigger != null)) };
        }
    }

    // ------------------------------------------------------------------ RLK_730 血液沸腾

    /// <summary>
    /// 血液沸腾（RLK_730）：「吸血。感染所有敌方随从。在你的回合结束时，它们受到2点伤害。」
    /// 打出时给敌方随从挂 RLK_730e；每个感染随从在施法者回合结束时吃 2 点，
    /// 这 2 点按吸血结算（附魔卡表自带 LIFESTEAL 机制，伤害后照实打掉的生命给施法者回血）。
    /// </summary>
    internal static class BloodBoil
    {
        internal const int DbfId = 81206;
        internal const int EnchantDbfId = 96195;     // RLK_730e
        private const string EnchantId = "RLK_730e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9093603a5ab1）。
        [LeagueCard("RLK_730", 81206, Version = "9093603a5ab1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(EnchantId, EntityType.OP_MINIONS) };
        }

        // RLK_730e：「在你的对手回合结束时，受到2点伤害。」（随从口中的对手就是沸腾的施法者。）
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0071c57d943f）。
        [LeagueCard("RLK_730e", 96195, Version = "0071c57d943f")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                EitherTurn = true,
                OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Controller == e.Game.CurrentPlayer),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(source is Enchantment enchantment) || !(enchantment.Target is Minion minion) ||
                        minion.Zone != minion.Controller.BoardZone) return;
                    int before = minion.Damage;
                    new EffectContext(game, controller.Id, source.Id, target?.Id, stack)
                        .Damage(minion.Id, 2);
                    // 吸血：这 2 点里真正打掉的（致命伤只算到死为止），给施法者的英雄回血。
                    int dealt = Math.Min(2, minion.Card.Health - before);
                    if (dealt > 0 && ((IPlayable)source).Card[GameTag.LIFESTEAL] == 1)
                        HealingRules.Lifesteal((IPlayable)source, dealt);
                }) } };
        }
    }

    // ------------------------------------------------------------------ RLK_741 窃魂者

    /// <summary>
    /// 窃魂者（RLK_741）：「战吼：消灭所有其他随从。每消灭一个敌方随从，获得1份残骸。」
    /// 自己除外，双方随从都消灭；敌方随从每只额外给一份残骸
    /// （自己随从死掉的那份残骸走引擎的死亡结算，本来就该给残骸的主人）。
    /// </summary>
    internal static class Soulstealer
    {
        internal const int DbfId = 81963;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 48b3fada9d7b）。
        [LeagueCard("RLK_741", 81963, Version = "48b3fada9d7b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var others = controller.BoardZone.Interactable.Where(m => m.Id != source.Id)
                    .Concat(controller.Opponent.BoardZone.Interactable).ToArray();
                int enemies = others.Count(m => m.Controller != controller);
                foreach (var minion in others)
                    minion.Destroy();
                CorpseRules.Gain(controller, enemies);
            }) };
        }
    }

    // ------------------------------------------------------------------ TOY_823 彩虹裁缝

    /// <summary>
    /// 彩虹裁缝（TOY_823）：「战吼：如果你的套牌中有鲜血，冰霜或邪恶符文牌，则对应获得吸血，复生或突袭。」
    /// 近似版：以战吼结算时自己还掌握着的牌（牌库、手牌、战场、墓地、暂离区）判断有没有符文牌
    /// （引擎标签 2196/2197/2198，来自卡表 runeCost）；文本是“开局的套牌”，洗入/被移除的差别见注释。
    /// 三种符文各有就各给一个关键字（效果走引擎的效果系统，沉默能抹掉）。
    /// </summary>
    internal static class RainbowSeamstress
    {
        internal const int DbfId = 104633;
        // 符文标签（卡表 runeCost → 引擎标签），编号来自 gen_league_facts.py。
        private const GameTag RuneBlood = (GameTag)2196;
        private const GameTag RuneFrost = (GameTag)2197;
        private const GameTag RuneUnholy = (GameTag)2198;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4524ed13e673）。
        [LeagueCard("TOY_823", 104633, Version = "4524ed13e673")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion minion)) return;
                var owned = controller.DeckZone.Cast<IPlayable>()
                    .Concat(controller.HandZone).Concat(controller.BoardZone)
                    .Concat(controller.GraveyardZone).Concat(controller.SetasideZone).ToArray();
                if (owned.Any(p => p.Card[RuneBlood] > 0))
                    Effects.Lifesteal.ApplyTo(minion);
                if (owned.Any(p => p.Card[RuneFrost] > 0))
                    new Effect(GameTag.REBORN, EffectOperator.SET, 1).ApplyTo(minion);
                if (owned.Any(p => p.Card[RuneUnholy] > 0))
                    Effects.Rush.ApplyTo(minion);
            }) };
        }
    }

    // ------------------------------------------------------------------ TTN_850 海拉

    /// <summary>
    /// 海拉（TTN_850）：「战吼：将全部三种疫病牌洗入你对手的牌库。在本局对战中，对手抽到的疫病不会终结。」
    /// 三种疫病（TTN_450t/t2/t3，抽到时施放）各洗一份进对手牌库；对手英雄挂上附魔 TTN_850e1，
    /// 对手每抽到一张疫病，就把一张同名的再洗回他的牌库（抽到时施放的疫病本身进了墓地，牌库数量不减）。
    /// </summary>
    internal static class Helya
    {
        internal const int DbfId = 97683;
        internal const int EnchantDbfId = 102033;    // TTN_850e1
        private const string EnchantId = "TTN_850e1";
        internal static readonly string[] PlagueIds = { "TTN_450t", "TTN_450t2", "TTN_450t3" };

        internal static bool IsPlague(Card card) => PlagueIds.Contains(card.Id);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f1f46be95f4）。
        [LeagueCard("TTN_850", 97683, Version = "0f1f46be95f4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var victim = controller.Opponent;
                foreach (string plagueId in PlagueIds)
                {
                    if (victim.DeckZone.IsFull) break;
                    Generic.ShuffleIntoDeck(victim, (IPlayable)source,
                        Entity.FromCard(victim, Cards.FromId(plagueId)));
                }
                Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, victim.Hero);
            }) };
        }

        // TTN_850e1：「疫病不会终结。」对手抽到疫病时再洗一份同名疫病回去。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e551fdec4c74）。
        [LeagueCard("TTN_850e1", 102033, Version = "e551fdec4c74")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DRAW) {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is IPlayable drawn) || !IsPlague(drawn.Card)) return;
                    var victim = controller.Opponent;
                    if (victim.DeckZone.IsFull) return;
                    Generic.ShuffleIntoDeck(victim, source, Entity.FromCard(victim, Cards.FromId(drawn.Card.Id)));
                }) } };
        }
    }

    // ------------------------------------------------------------------ TTN_450t/t2/t3 三种疫病

    /// <summary>
    /// 三种疫病都是「抽到时施放：受到2点伤害，再各做各的」，不吃法术强度（卡表机制 ImmuneToSpellpower）。
    /// 施法者是抽到它的人（HandEntryTask 的 controller）：
    /// 鲜血疫病（TTN_450t）为敌方英雄恢复2点；邪恶疫病（TTN_450t2）为你的对手召唤一个2/2的亡灵
    /// （卡表里没有这张衍生，用同数值的食尸鬼 ICC_900t 顶替，差异已记录）；
    /// 冰霜疫病（TTN_450t3）你的下一张牌法力值消耗增加（1）点（附魔 TTN_450e，写法同 REV_939e 的下一张牌减费）。
    /// </summary>
    internal static class Plagues
    {
        internal const int BloodDbfId = 101924;      // TTN_450t
        internal const int UnholyDbfId = 101927;     // TTN_450t2
        internal const int FrostDbfId = 101928;      // TTN_450t3
        internal const int FrostEnchantDbfId = 97359;   // TTN_450e
        internal const int GhoulDbfId = 45305;       // ICC_900t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8d7defaf07c8）。
        [LeagueCard("TTN_450t", 101924, Version = "8d7defaf07c8")]
        internal static void ConfigureBlood(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = StateTaskList.Chain(
                new DamageTask(2, EntityType.HERO),
                new HealTask(2, EntityType.OP_HERO)) };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 949e9756b0bf）。
        [LeagueCard("TTN_450t2", 101927, Version = "949e9756b0bf")]
        internal static void ConfigureUnholy(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = new CustomTask((game, controller, source, target, stack) => {
                new DamageTask(2, EntityType.HERO).Process(game, controller, source, target, stack);
                var opponent = controller.Opponent;
                if (opponent.BoardZone.IsFull) return;
                var ghoul = (Minion)Entity.FromCard(opponent, Cards.FromId("ICC_900t"));
                Generic.SummonBlock(game, ghoul, -1, null);
            }) };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1b3d9ab6da74）。
        [LeagueCard("TTN_450t3", 101928, Version = "1b3d9ab6da74")]
        internal static void ConfigureFrost(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = StateTaskList.Chain(
                new DamageTask(2, EntityType.HERO),
                new CustomTask((game, controller, source, target, stack) =>
                    Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_450e"), (IPlayable)source, controller.Hero))) };
        }

        // TTN_450e：「你的下一张牌法力值消耗增加（1）点。」本家打出下一张牌时撤掉（同 REV_939e）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 42340a88e77a）。
        [LeagueCard("TTN_450e", 97359, Version = "42340a88e77a")]
        internal static void ConfigureFrostEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.AddCost(1)),
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                } };
        }

        // ICC_900t：2/2 亡灵食尸鬼，白板（定义来自卡表）。
        internal static void ConfigureGhoul(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ VAC_514 恐惧猎犬训练师

    /// <summary>
    /// 恐惧猎犬训练师（VAC_514）：「突袭。亡语：召唤一只1/1并具有复生的恐惧猎犬。」突袭来自卡表机制，
    /// 亡语召唤 VAC_514t（定义带复生）。
    /// </summary>
    internal static class DreadhoundHandler
    {
        internal const int DbfId = 105855;
        internal const int TokenDbfId = 111484;      // VAC_514t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 937c12e55c47）。
        [LeagueCard("VAC_514", 105855, Version = "937c12e55c47")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new SummonTask("VAC_514t") };
        }

        // VAC_514t：1/1 复生的恐惧猎犬，白板。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 233d98fe7680）。
        [LeagueCard("VAC_514t", 111484, Version = "233d98fe7680")]
        internal static void ConfigureToken(Card card) => card.Implemented = true;
    }

    // ------------------------------------------------------------------ WW_373 矿坑老板雷斯卡

    /// <summary>
    /// 矿坑老板雷斯卡（WW_373）：「突袭。在本局对战中每有一个随从死亡，本牌的法力值消耗便减少（1）点。
    /// 亡语：随机夺取一个敌方随从的控制权。」
    /// 减费用引擎现成的 AdaptiveCostEffect，数值从对局历史事实里数（只数随从的死亡，两边都算）；
    /// 亡语是随机敌人 + 夺取控制权的现成组合（写法同地下城宝物里的夺控）。
    /// </summary>
    internal static class ReskaThePitBoss
    {
        internal const int DbfId = 101375;

        private static int MinionDeaths(IPlayable source) => source.Game.HistoryFacts.Query.Deaths()
            .Count(f => f.DefinitionKnown && f.Definition.ReadDefinition().Type == CardType.MINION);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7dad2dcce7aa）。
        [LeagueCard("WW_373", 101375, Version = "7dad2dcce7aa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 文本里的（0）是计数：客户端显示同样从历史事实里算。
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, MinionDeaths);
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(MinionDeaths),
                DeathrattleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS),
                    new ControlTask(EntityType.STACK)) };
        }
    }

    // ------------------------------------------------------------------ YOG_511 黑暗符文

    /// <summary>
    /// 黑暗符文（YOG_511）：「发现一张武器牌。消耗3份残骸，使其获得+1/+1。」
    /// 发现一张武器进手牌（选项就是随机的武器牌，引擎的 DiscoverTask 按牌型给），
    /// 回答后残骸够 3 份就花掉，给选中的那张挂 YOG_511e（武器 +1 攻击 +1 耐久，耐久走 health）。
    /// 没残骸就只发现。
    /// </summary>
    internal static class RunesOfDarkness
    {
        internal const int DbfId = 101012;
        internal const int EnchantDbfId = 101839;    // YOG_511e
        private const string EnchantId = "YOG_511e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6895b1f65f06）。
        [LeagueCard("YOG_511", 101012, Version = "6895b1f65f06")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DiscoverTask(CardType.WEAPON, CardClass.INVALID,
                default, ChoiceAction.HAND, new CustomTask((game, controller, source, target, stack) => {
                    if (target == null || !CorpseRules.TrySpend(controller, 3, (IPlayable)source)) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, target);
                })) };
        }

        // YOG_511e：+1/+1（武器的攻击力 +1、耐久 +1；耐久走 DURABILITY，附魔直接打在武器实体上）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2316431ac8ff）。
        [LeagueCard("YOG_511e", 101839, Version = "2316431ac8ff")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1),
                new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
        }
    }
}
