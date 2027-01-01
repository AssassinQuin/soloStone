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
    internal static partial class BeaststalkerTavish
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

        private static void ReturnInstead(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell)) return;
            // 反制只有一个生效：CounterRules 取奥秘和武装随手里最早进场的那份。触发比那次判定先跑，这里按同一条
            // 规则先问「会被取去的是不是这份奥秘」；不是就不挂标签、不挂费用，让更早的反制照常把法术反制掉。
            if (!ReferenceEquals(CounterRules.First(controller.Opponent, CardType.SPELL), source)) return;
            spell[SisterSvalna.ReturnToHand] = 1;
            Generic.AddEnchantmentBlock(game, Cards.FromId("AV_113t9e"), (IPlayable)source, spell);
        }

        // ATTACK 类奥秘共用的条件：被攻击的一方（事件的 EventTarget）是这份奥秘的主人的某种角色。
        // 触发条件算在事件源（攻击者）身上，攻击者必是对面，所以「对面英雄/随从」就是「我的英雄/随从」。
        private static SelfCondition OwnerDefenderIs(CardType type) => new SelfCondition(attacker =>
            attacker.Game.CurrentEventData?.EventTarget is ICharacter defender
            && defender.Card.Type == type && defender.Controller == attacker.Controller.Opponent);
    }
}
