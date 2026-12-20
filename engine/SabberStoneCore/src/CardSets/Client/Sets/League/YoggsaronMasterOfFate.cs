using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 尤格-萨隆，命运主宰（DMF_004，dbf 60445）：10 费 7/5。
    /// 「战吼：在本局对战中，如果你施放过 10 个法术，转动尤格-萨隆的命运之轮。」
    /// 施法计数从对局历史事实里读（本方已完成的施法，照埃尔文野猪的口径）；满 10 个就转轮。
    /// 六个结局（卡表的 DMF_004t1..t6）随机转出一个当场执行。近似：游戏里先亮三扇再随机开一扇，
    /// 每扇概率仍是 1/6，这里直接随机一扇，代币本身不进场。
    /// 各结局：
    ///  神秘魔盒（t1）——按战吼前数好的施法数随机施放等量的法术（数量先取好，战吼自己施放的不计入，
    ///    不会滚雪球；封顶 40 次）；
    ///  命运之手（t2）——随机法术把手牌填满，这些法术本回合 0 费（一回合限期的费用效果）；
    ///  血肉诅咒（t3）——随机随从填满场面，再给这些随从突袭；
    ///  夺心护目镜（t4）——夺取三个随机敌方随从的控制权（不足给现有的）；
    ///  吞噬之饥（t5）——消灭所有其他随从，尤格-萨隆获得它们的攻击力和生命值（按消灭时的当前属性）；
    ///  燃烧权杖（t6）——随机施放炎爆术直到一方英雄死亡（封顶 30 发）。
    /// </summary>
    internal static class YoggsaronMasterOfFate
    {
        internal const int DbfId = 60445;
        private const string Pyroblast = "CS2_029";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4fa9a298f9f4）。
        [LeagueCard("DMF_004", 60445, Version = "4fa9a298f9f4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(source => SpellsCast(source) >= 10),
                    new CustomTask(Spin))
            };
        }

        private static int SpellsCast(IPlayable source) => source.Game.HistoryFacts.Query.Casts()
            .Count(f => f.ControllerId == source.Controller.Id && f.Outcome == HistoryCastOutcome.Completed);

        private static void Spin(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            int casts = SpellsCast((IPlayable)source);
            game.OnRandomHappened(true);
            switch (game.Random.Next(6))
            {
                case 0: MysteryBox(game, controller, source, stack, casts); break;
                case 1: HandOfFate(game, controller, source); break;
                case 2: CurseOfFlesh(game, controller, source, stack); break;
                case 3: MindControlGoggles(game, controller, source); break;
                case 4: HungeringDevourer(game, source); break;
                default: BurningSceptre(game, controller, source, stack); break;
            }
        }

        // 神秘魔盒：随机施放 casts 个法术。
        private static void MysteryBox(Game game, Controller controller, IEntity source,
            TaskStack stack, int casts)
        {
            var task = new CastRandomSpellTask();
            for (int i = 0; i < Math.Min(40, casts) && game.State != State.COMPLETE; i++)
                task.Process(game, controller, source, null, stack);
        }

        // 命运之手：随机法术填满手牌，本回合 0 费。
        private static void HandOfFate(Game game, Controller controller, IEntity source)
        {
            Card[] pool = Cards.RandomPool(game, PoolDestination.Other, source).All
                .Where(card => card.Type == CardType.SPELL && !card.IsQuest && card.Implemented).ToArray();
            if (pool.Length == 0) return;
            int guard = 0;
            while (!controller.HandZone.IsFull && guard++ < 10)
            {
                Card spell = pool[game.Random.Next(pool.Length)];
                game.OnRandomHappened(true);
                var playable = Entity.FromCard(controller, spell,
                    new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id },
                    controller.SetasideZone);
                if (!Generic.AddHandPhase(controller, playable)) break;
                new Effect(GameTag.COST, EffectOperator.SET, 0).ApplyTo(playable, oneTurnEffect: true);
            }
        }

        // 血肉诅咒：随机随从填满场面，给这些随从突袭。
        private static void CurseOfFlesh(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] pool = Cards.RandomPool(game, PoolDestination.Summon, source).All
                .Where(card => card.Type == CardType.MINION && card.Implemented).ToArray();
            if (pool.Length == 0) return;
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            var summoned = new List<int>();
            while (!controller.BoardZone.IsFull && game.State != State.COMPLETE)
            {
                Card card = pool[game.Random.Next(pool.Length)];
                game.OnRandomHappened(true);
                summoned.Add(ctx.Summon(card.Id));
            }
            foreach (int id in summoned)
                if (game.IdEntityDic[id] is Minion minion && minion.Zone == controller.BoardZone)
                    Effects.Rush.ApplyTo(minion);
        }

        // 夺心护目镜：夺取三个随机敌方随从的控制权。
        private static void MindControlGoggles(Game game, Controller controller, IEntity source)
        {
            Minion[] enemies = controller.Opponent.BoardZone.Interactable
                .Where(m => !m.Untouchable && !m.IsImmune).ToArray();
            foreach (Minion victim in enemies.OrderBy(_ => game.Random.Next()).Take(3))
                new ControlTask(EntityType.TARGET).Process(game, controller, source, victim, new TaskStack());
        }

        // 吞噬之饥：消灭所有其他随从，获得它们的攻击力和生命值。
        private static void HungeringDevourer(Game game, IEntity source)
        {
            var yogg = (Minion)source;
            Minion[] others = game.Player1.BoardZone.Interactable.Concat(game.Player2.BoardZone.Interactable)
                .Where(m => m != yogg && !m.ToBeDestroyed).ToArray();
            if (others.Length == 0) return;
            int attack = others.Sum(m => m.AttackDamage), health = others.Sum(m => m.Health);
            foreach (Minion minion in others) minion.Destroy();
            game.DeathProcessingAndAuraUpdate();
            if (yogg.Zone != yogg.Controller.BoardZone) return;
            Effects.Attack_N(attack).ApplyTo(yogg);
            Effects.Health_N(health).ApplyTo(yogg);
        }

        // 燃烧权杖：随机施放炎爆术直到一方英雄死亡。
        private static void BurningSceptre(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var task = new CastRandomSpellTask(card => card.Id == Pyroblast);
            for (int i = 0; i < 30 && game.State != State.COMPLETE; i++)
                task.Process(game, controller, source, null, stack);
        }
    }
}
