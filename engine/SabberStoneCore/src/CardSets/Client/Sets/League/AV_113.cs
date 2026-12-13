using System;
using System.Linq;
using SabberStoneCore.Actions;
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
    /// 野兽追猎者塔维什（AV_113，dbf 67803）：6 费 30 血 5 甲的猎人传说英雄牌，卡表文本「战吼：发现并施放两张强化的奥秘牌。」
    /// 英雄技能召唤宠物（AV_113p，dbf 67807）：2 费「召唤一个动物伙伴。」六张强化奥秘和它们的衍生牌也在这一个文件里
    /// （t1/t2/t3/t7/t8/t9、附魔 t2e/t9e、蛇 t3t2）。
    /// 规则出处（Hearthstone Wiki 的 Beaststalker Tavish、Summon Pet、六张 Improved_* 页，2026-12-13 下载原页读过；
    /// 原版 Open the Cages、Pack Tactics、Ice Trap 三页同日另下）：卡面如各节引文；各页补丁记录都只有「Patch
    /// 22.0.0.126807 (2021-11-30): Added.」（Summon Pet 另有 22.0.2 降为 2 费、25.0.0 去掉开头的「英雄技能」字样），
    /// 没有后续的行为修正。
    /// 读法（记在追踪表第 9 节）：
    /// - 战吼的池是这六张强化奥秘，去掉自己奥秘区里已经挂着的（真实游戏里挂不上去的秘密不进发现，同泰坦锻造陷阱）；
    ///   第二次发现因此不再有第一次选中的那张——卡页没写这一句，按同一读法做。
    /// - 「if you control two minions」按「至少两只」读（强化打开兽笼的页面和原版页面是同一句话，页面没有单独说明）。
    /// - 「summon two 3/3 copies」是被攻击的那只友方随从的两份 3/3 复制（原版 Pack Tactics 页的 Wiki mechanics 列了
    ///   Copy、Set attack、Set health；强化的页面同句）。复制是另起的实体，不继承被攻击者的其他效果（同街舞起跳的舞者）。
    /// - 「当你的对手施放一个法术」走引擎的 CAST_SPELL 事件，它只对从手里打出的法术发（Actions/PlayCard.PlaySpell，
    ///   同「施放后」类触发的零售规则）；效果施放的法术不触发它。
    /// - 强化冰霜陷阱同时是卡在这里声明的一张法术反制（Actions/CounterRules 按声明找）：如果对手那边还有更早挂上的
    ///   反制（奥秘或武装的随从），CounterRules 取最早进场的那个、只有它生效——所以触发任务先问「这份奥秘是不是会被
    ///   取去的那一个」，不是就按兵不动，让更早的反制把法术反制掉（移出对局，不回手）。
    /// - 「把它退回他们的手牌」是引擎法术结算出口读的「回手」标签（SisterSvalna.ReturnToHand；反制的结算被记为被反制，
    ///   不生效、不退费——冰陷阱页没有写退费，按反制同路走），回手后挂 t9e「费用加（2）」。
    /// </summary>
    internal static class BeaststalkerTavish
    {
        internal const int DbfId = 67803;
        internal const int HeroPowerDbfId = 67807;

        /// <summary>六张强化奥秘，按 wild.json 的行序（t1、t2、t3、t7、t8、t9）。</summary>
        internal static readonly string[] ImprovedSecrets =
            { "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7", "AV_113t8", "AV_113t9" };

        // ------------------------------------------------------------------ AV_113 塔维什

        [LeagueCard("AV_113", DbfId, Version = "cc9c61934c6f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 战吼两次发现、两次施放：写法同熔锻后的泰坦锻造陷阱（TTN_302t），第一次选完施放完才开第二次。
            // 两段都带 DiscoverRealRules.PrepareDiscover：卡面说的是「发现」（Discover 页 Notes：玩家必须从给的牌里选一张），
            // 这两张选完要算一次发现完成——「在你发现一张牌后」的触发（游侠斥候：两张强化的奥秘各给一张复制）才能收到。
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/av-113/v1",
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), CastChosen,
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), CastChosen) };
        }

        // 六张强化奥秘里还没挂在自己奥秘区的那几张，随机取三张不重复（不到三张就全给）；奥秘区满了不开选择。
        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            if (controller.SecretZone.IsFull) return Array.Empty<Card>();
            var pool = ImprovedSecrets.Select(Cards.FromId)
                .Where(possible => !controller.SecretZone.HasSameCard(possible)).ToArray();
            return pool.Length == 0 ? Array.Empty<Card>()
                : new EffectContext(game, controller.Id, source.Id, null, stack).SampleDistinct(pool, 3);
        }

        // 选中哪张就把哪张施放掉：它从搁置区进秘密栏（本回合施放的奥秘等到回合结束才生效，引擎原路）。
        private static readonly ISimpleTask CastChosen = new CustomTask((game, controller, source, target, stack) =>
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen != null && chosen.Zone == controller.SetasideZone && !controller.SecretZone.IsFull)
                Generic.CastSpell(controller, game, (Spell)chosen, null, 0);
        });

        // ------------------------------------------------------------------ AV_113p 召唤宠物

        [LeagueCard("AV_113p", HeroPowerDbfId, Version = "6b6fc528cfce")]
        internal static void ConfigureSummonPet(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack)
                => SummonCompanions(game, controller, source, 1)) };
        }

        // 一只动物伙伴：从伙伴名册随机取（CompanionRules.Roster，升级过的名册照升级后的），召唤走引擎的召唤任务
        // （场面满了它自己召唤不出来），写法同 CompanionRules.SummonExtras。
        private static void SummonCompanions(Game game, Controller controller, IEntity source, int count)
        {
            string[] roster = CompanionRules.Roster(controller);
            for (int i = 0; i < count && game.State != State.COMPLETE; i++)
            {
                string id = roster[game.Random.Next(roster.Length)];
                game.OnRandomHappened(true);
                new SummonTask(id, SummonSide.SPELL).Process(game, controller, source, null);
            }
        }

        // ------------------------------------------------------------------ AV_113t1 强化爆炸陷阱

        /// <summary>强化爆炸陷阱（AV_113t1，dbf 67804）：2 费奥秘。「当你的英雄受到攻击，对所有敌人造成$3点伤害。」
        /// 触发和结算照上游爆炸陷阱 EX1_610（ATTACK、防御者是己方英雄、对所有敌人造成伤害），伤害按强化版是 3；
        /// 防御者再加一道「是这份奥秘的主人的英雄」的判断，自己的进攻不点亮它。</summary>
        [LeagueCard("AV_113t1", 67804, Version = "ce7bc2e424d7")]
        internal static void ConfigureImprovedExplosiveTrap(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.HERO),
                    SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.ENEMIES, true))
                }
            };
        }

        // ------------------------------------------------------------------ AV_113t2 强化冰冻陷阱

        /// <summary>强化冰冻陷阱（AV_113t2，dbf 67805）：2 费奥秘。「当一个敌方随从攻击时，将其移回拥有者的手牌，并且法力值消耗增加（4）点。」
        /// 触发和结算照上游冰冻陷阱 EX1_611（ATTACK、攻击者是敌随从、退回攻击者的手牌、退回后挂费用），
        /// 费用从 +(2) 改为 +(4)，费用挂定义行里就有的附魔 AV_113t2e。攻击被退回的随从打断（引擎的攻击proposal作废）。</summary>
        [LeagueCard("AV_113t2", 67805, Version = "a0aa2ddc5945")]
        internal static void ConfigureImprovedFreezingTrap(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                        new FlagTask(true, ComplexTask.Secret(
                            new ReturnHandTask(EntityType.TARGET),
                            new AddEnchantmentTask("AV_113t2e", EntityType.TARGET))))
                }
            };
        }

        // AV_113t2e「冰冻」（dbf 67806）：「费用加（4）点。」
        [LeagueCard("AV_113t2e", 67806, Version = "d3d57ebaa432")]
        internal static void ConfigureFreezingEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(4)) };
        }

        // ------------------------------------------------------------------ AV_113t3 强化毒蛇陷阱

        /// <summary>强化毒蛇陷阱（AV_113t3，dbf 67808）：2 费奥秘。「当你的随从受到攻击时，召唤三条2/2的蛇。」
        /// 触发照上游毒蛇陷阱 EX1_554（ATTACK、防御者是己方随从、召唤三条蛇），蛇从 1/1 的 EX1_554t 换成 2/2 的
        /// AV_113t3t2；防御者同样加「是这份奥秘的主人的随从」的判断。</summary>
        [LeagueCard("AV_113t3", 67808, Version = "4d80f253e66a")]
        internal static void ConfigureImprovedSnakeTrap(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.MINION),
                    SingleTask = ComplexTask.Secret(new SummonTask("AV_113t3t2", 3))
                }
            };
        }

        // AV_113t3t2「蛇」（dbf 75069）：2 费 2/2 野兽，白板衍生随从。
        [LeagueCard("AV_113t3t2", 75069, Version = "fad0ad59bd0f")]
        internal static void ConfigureSnake(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // ------------------------------------------------------------------ AV_113t7 强化集群战术

        /// <summary>强化集群战术（AV_113t7，dbf 70207）：2 费奥秘。「当一个友方随从受到攻击时，召唤两个该随从的3/3的复制。」
        /// 读法见文件头：复制的是被攻击的那只随从（事件里的防御者），两份、各 3/3；复制是另起的实体，召唤前把攻击、
        /// 生命写成 3/3（进战场前带自己的数值，同星舰的发射体）。场面满了就不召唤（召唤任务同款判断）。</summary>
        [LeagueCard("AV_113t7", 70207, Version = "3e8d492be4cc")]
        internal static void ConfigureImprovedPackTactics(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = OwnerDefenderIs(CardType.MINION),
                    SingleTask = ComplexTask.Secret(new CustomTask(SummonTwoCopies))
                }
            };
        }

        private static void SummonTwoCopies(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 被攻击的友方随从是攻击事件的防御者（EventTarget）；攻击任务里它还活着（战斗还没发生）。
            if (!(game.CurrentEventData?.EventTarget is Minion defender) || defender.Controller != controller
                || defender.Zone != controller.BoardZone) return;
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull && game.State != State.COMPLETE; i++)
            {
                var copy = (Minion)Entity.FromCard(controller, defender.Card,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                copy.AttackDamage = 3;
                copy.BaseHealth = 3;
                Generic.SummonBlock(game, copy, -1, null);
            }
        }

        // ------------------------------------------------------------------ AV_113t8 强化打开兽笼

        /// <summary>强化打开兽笼（AV_113t8，dbf 70208）：2 费奥秘。「当你的回合开始时，如果你控制着两个随从，
        /// 召唤两个动物伙伴。」回合开始的触发照原版打开兽笼的句子（TURN_START，只在自己的回合开始发，引擎对
        /// 奥秘的回合开始触发不按「当回合施放」挡）；「两只」的判断按「至少两只」读（读法见文件头），条件不满足
        /// 奥秘不翻开、留着。伙伴同召唤宠物。</summary>
        [LeagueCard("AV_113t8", 70208, Version = "077ab6543cd5")]
        internal static void ConfigureImprovedOpenTheCages(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    Condition = new SelfCondition(owner => owner.Controller.BoardZone.Count >= 2),
                    SingleTask = ComplexTask.Secret(new CustomTask((game, controller, source, target, stack)
                        => SummonCompanions(game, controller, source, 2)))
                }
            };
        }

        // ------------------------------------------------------------------ AV_113t9 强化冰霜陷阱

        /// <summary>强化冰霜陷阱（AV_113t9，dbf 71468）：2 费奥秘。「当你的对手施放一个法术时，改为将其移回拥有者的手牌，并且法力值消耗增加（2）点。」
        /// 它在秘密区里的时候同时是卡在这里声明的一张法术反制（Counters；找反制、翻开最早进场的
        /// 那一份都在 Actions/CounterRules）：CAST_SPELL 触发任务先把「回手」标签和 t9e「费用加（2）」挂到被施放的法术上
        /// （事件源作为 target 进任务），随后的反制结算把它记为被反制——不生效、不退费——结算出口按标签把它送回施法者的
        /// 手牌（手牌满了进墓地）。如果对面还有更早挂上的反制，本奥秘按兵不动（读法见文件头），法术被更早的反制反制掉。
        /// </summary>
        [LeagueCard("AV_113t9", 71468, Version = "5faa3b3ef3d1")]
        internal static void ConfigureImprovedIceTrap(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Counters = CardType.SPELL;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask(ReturnInstead)
                }
            };
        }

        private static void ReturnInstead(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell)) return;
            // 反制只有一个生效：CounterRules 取奥秘和武装随手里最早进场的那份。触发比那次判定先跑，这里按同一条
            // 规则先问「会被取去的是不是这份奥秘」；不是就不挂标签、不挂费用，让更早的反制照常把法术反制掉。
            if (!ReferenceEquals(CounterRules.First(controller.Opponent, CardType.SPELL), source)) return;
            spell[SisterSvalna.ReturnToHand] = 1;
            Generic.AddEnchantmentBlock(game, Cards.FromId("AV_113t9e"), (IPlayable)source, spell);
        }

        // AV_113t9e「强能冰霜」（dbf 71469）：「费用加（2）点。」
        [LeagueCard("AV_113t9e", 71469, Version = "cc9ada8b2888")]
        internal static void ConfigureMegaFrostyEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(2)) };
        }

        // ATTACK 类奥秘共用的条件：被攻击的一方（事件的 EventTarget）是这份奥秘的主人的某种角色。
        // 触发条件算在事件源（攻击者）身上，攻击者必是对面，所以「对面英雄/随从」就是「我的英雄/随从」。
        private static SelfCondition OwnerDefenderIs(CardType type) => new SelfCondition(attacker =>
            attacker.Game.CurrentEventData?.EventTarget is ICharacter defender
            && defender.Card.Type == type && defender.Controller == attacker.Controller.Opponent);
    }
}
