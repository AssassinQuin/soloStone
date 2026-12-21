using System;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    public static class CthunRules
    {
        private const GameTag Ledger = (GameTag)31160;
        private const GameTag Discount = (GameTag)31161;
        internal const GameTag PendingAttackSource = (GameTag)31162;
        // 定义级声明标签（卡在自己的文件里声明，引擎不认卡号——2026-12-19 规范评审把两个卡号判别点改掉）：
        // DiscountHolder：手牌里的这张享受古神仪式的连击降费（克苏恩，帝国之眼）；
        // RitualSource：这张卡的技能走仪式共管（克苏恩之礼 BE_726：伤害源是它自己、带吸血捕获、对局终止即停）。
        private const GameTag DiscountHolder = (GameTag)31163;
        private const GameTag RitualSource = (GameTag)31164;
        internal const string AttackRecipeKey = "engine/cthun/after-attack/v1";
        internal static readonly SuspendableTask AttackRecipe = ExternalAbility(AttackRecipeKey);
        private static readonly string[] Catalog = { "BE_013t1", "BE_013t2", "BE_013t3", "BE_013t4" };
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31160 && (int)tag <= 31164;
        public static int Progress(Controller controller) => controller[Ledger];
        public static void DeclareDiscountHolder(Card card) => card.Tags[DiscountHolder] = 1;
        public static void DeclareRitualSource(Card card) => card.Tags[RitualSource] = 1;
        public static int CostReduction(IPlayable card) => card.Card[DiscountHolder] == 1 ? card.Controller[Discount] : 0;

        public static SuspendableTask ExternalAbility(string key) => Ability(key,
            new[] { "BE_013t1", "BE_013t2", "BE_013t3", "BE_013t4" });

        public static ISimpleTask[] TwoAbilities(string key) => new ISimpleTask[] {
            ExternalAbility(key + "/first"),
            new CustomTask((g,c,s,t,stack) => stack.Number3 = stack.Number1),
            Second(key, 0), Second(key, 1), Second(key, 2), Second(key, 3)
        };

        private static SuspendableTask Second(string key, int first) => StateTaskList.Suspendable(key + "/second/" + first,
            new CustomTask((g,c,s,t,stack) => stack.Number = stack.Number3),
            new NumberConditionTask(first, RelaSign.EQ),
            new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
            Ability(key + "/remaining/" + first, Catalog.Where((_, i) => i != first).ToArray()));

        private static SuspendableTask Ability(string key, string[] offers) => StateTaskList.Suspendable(key,
            new DiscoverThenContinueTask(offers[0], offers.Skip(1).ToArray()),
            new CustomTask((g,c,s,t,stack) => {
                var ability = stack.Playables.Last();
                c.SetasideZone.Remove(ability);
                ability[GameTag.ZONE] = (int)Zone.PLAY;
                if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ability));
                stack.Number1 = Array.IndexOf(Catalog, ability.Card.Id);
                stack.Number2 = ability.Id;
                stack.Number = stack.Number1;
                stack.Playables.Clear();
                c[Ledger] |= 1 << stack.Number1;
                if (stack.Number1 != 2) Resolve(g,c,s,ability,null);
            }),
            StateTaskList.Suspendable(key + "/glare",
                new NumberConditionTask(2, RelaSign.EQ),
                new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                    cardType: CardType.MINION)),
                new CustomTask((g,c,s,t,stack) => Resolve(g,c,s,g.IdEntityDic[stack.Number2],stack.Playables.LastOrDefault()))));

        private static int RitualAmount(IPlayable source, int amount)
        {
            int shadow = source.Controller.BoardZone.Where(m => !m.IsSilenced && !m.Untouchable)
                .Aggregate(source.Controller[(GameTag)1950], (sum, m) => DamageArithmetic.Add(sum,m[(GameTag)1950]));
            return SpellDamageRules.Amount(source, DamageArithmetic.Add(amount,shadow));
        }

        internal static readonly SuspendableTask OnBoardRecipe = OldGodRules.Recipe("engine/old-god/cthun/v1",
            new CustomTask((g,c,s,t,stack) => {
                c[Ledger] |= 1 << stack.Number1;
                if (stack.Number1 != 2) Resolve(g,c,s,g.IdEntityDic[stack.Number2],null,stack.Number3,onBoard:true);
            }),
            OldGodRules.Branch("engine/old-god/cthun/glare/v1",2,
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board,SelectorSide.Enemy,cardType:CardType.MINION)),
                new CustomTask((g,c,s,t,stack) => Resolve(g,c,s,g.IdEntityDic[stack.Number2],stack.Playables.LastOrDefault(),stack.Number3,onBoard:true))));

        private static void Resolve(Game game, Controller controller, IEntity source, IPlayable ability, IPlayable target, int multiplier = 1, bool onBoard = false)
        {
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, ability.Id, "", -1, target?.Id ?? 0));
            try
            {
                switch (ability.Card.Id)
                {
                    case "BE_013t1":
                        // 克苏恩的愤怒是 6 点（卡面「造成6点伤害，随机分配到所有敌人身上」；wiki 的 C'Thun, Eye of the
                        // Empire 页 article_notes：四倍后 24＝6×4）。记录真相：10_50_36-01 第 26 步（0 基 25）窗口
                        // 6 发全在两只 4 血狂热者上（3+3、英雄 0）；22_11_40-02 第 37 步、15_50_05-19 第 38 步都是
                        // 6 点全在英雄身上——引擎的 7 发（7/21）多算一发。仪式那条（克苏恩之礼 BE_726 触发的是
                        // 同一组技能，卡面同文）一并按 6。
                        int missiles = source.Card[RitualSource] == 1 ? RitualAmount((IPlayable)source, 6) : 6 * multiplier;
                        for (int i = 0; i < missiles && (source.Card[RitualSource] != 1 || game.State != State.COMPLETE); i++)
                        {
                            var enemies = controller.Opponent.BoardZone.GetAll().Where(m => !m.Untouchable && !m.IsDead)
                                .Cast<ICharacter>().Concat(new[] { controller.Opponent.Hero }).Where(e => !e.IsDead).ToArray();
                            if (enemies.Length == 0) break;
                            var hit = enemies[game.Random.Next(enemies.Length)];
                            if (onBoard) OnBoardDamage(game,controller,(Minion)source,ability,(IPlayable)hit,1,false);
                            else new DamageTask(1, EntityType.TARGET).Process(game,controller,source.Card[RitualSource] == 1 ? source : ability,hit);
                            game.DeathProcessingAndAuraUpdate();
                        }
                        break;
                    case "BE_013t2":
                        var friends = controller.BoardZone.GetAll().Where(m => m.Id != source.Id && !m.Untouchable && !m.IsDead).ToList();
                        // 倍率口径：四技能全触发后的「翻四倍」是 ×4（wiki article_notes 的四个数值全是 4 倍），
                        // OldGodRules 的 Number3 在四倍时给 4——厌憎的加成卡照倍率换：×1 用 BE_013t2e1（+2/+2），
                        // ×4 用 BE_013t2e2（+8/+8）。
                        for (int i = 0; i < 2 && friends.Count != 0; i++)
                        {
                            int pick = game.Random.Next(friends.Count); var friend = friends[pick]; friends.RemoveAt(pick);
                            Generic.AddEnchantmentBlock(game, Cards.FromId(multiplier == 4 ? "BE_013t2e2" : "BE_013t2e1"), ability, friend);
                        }
                        break;
                    case "BE_013t3":
                    case "BE_013t6":
                        if (target != null)
                        {
                            if (onBoard)
                            {
                                ability[GameTag.LIFESTEAL] = 1;
                                OnBoardDamage(game,controller,(Minion)source,ability,target,5 * multiplier,true);
                                break;
                            }
                            var damageSource = source.Card[RitualSource] == 1 ? (IPlayable)source : ability;
                            int lifesteal = damageSource[GameTag.LIFESTEAL];
                            damageSource[GameTag.LIFESTEAL] = 1;
                            try { new DamageTask(source.Card[RitualSource] == 1 ? RitualAmount(damageSource,5 * multiplier) : 5 * multiplier, EntityType.TARGET).Process(game,controller,damageSource,target); }
                            finally { if (source.Card[RitualSource] == 1) damageSource[GameTag.LIFESTEAL] = lifesteal; }
                        }
                        break;
                    case "BE_013t4":
                        var context = new EffectContext(game,controller.Id,ability.Id);
                        int position = source is Minion minion && minion.Zone == controller.BoardZone
                            ? minion.ZonePosition : controller.BoardZone.SlotCount;
                        // 两个狂热者夹住本体（零售，2026-12-19 的重演库 game-2026_12_16_19_43_12-27 第 22 步的
                        // 盘面 [.., 狂热者, 本体, 狂热者, ..]）：第一个落在本体的格子上（本体右移一位），第二个
                        // 落在本体新的右侧一格——第二个的位置要越过本体那一位（+2，+1 会插到本体的左边）。
                        if (multiplier == 1) { context.Summon("BE_013t5",position); context.Summon("BE_013t5",position + 2); break; }
                        // 四倍的狂热者是 8/8（wiki article_notes：「Servants of C'Thun will summon two 8/8 Fanatics
                        // with Taunt」＝2/2 的四倍）；旧的 6/9 是按 ×3 折出来的，没有卡面或记录依据。
                        for (int i = 0; i < 2; i++) {
                            if (controller.BoardZone.IsFull) break;
                            var fanatic = (Minion)Entity.FromCard(controller,Cards.FromId("BE_013t5"));
                            if (multiplier == 4) { fanatic.AttackDamage = 8; fanatic.BaseHealth = 8; }
                            Generic.SummonBlock(game,fanatic,Math.Min(position + i * 2,controller.BoardZone.SlotCount),ability);
                        }
                        break;
                    default: throw new InvalidOperationException("Unknown external C'Thun ability.");
                }
                game.DeathProcessingAndAuraUpdate();
            }
            finally
            {
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                ability[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
            }
        }

        private static void OnBoardDamage(Game game, Controller owner, Minion body, IPlayable ability,
            IPlayable target, int amount, bool lifesteal)
        {
            long before = game.HistoryFacts.Query.Damage().LastOrDefault()?.Sequence ?? -1;
            new DamageTask(amount,EntityType.TARGET).Process(game,owner,body,target);
            var hit = game.HistoryFacts.Query.Damage().FirstOrDefault(f => f.Sequence > before && f.SourceId == body.Id && f.VictimId == target.Id);
            if (hit == null || hit.Amount <= 0) return;
            if (body.HasStealth) body.HasStealth = false;
            // Glare has Lifesteal even when the body does not; never double a body's own Lifesteal.
            if (lifesteal && !body.HasLifeSteal) HealingRules.Lifesteal(ability,hit.Amount);
        }

        public static void QueueAttackAbility(Controller controller, IEntity source)
        {
            if (controller[PendingAttackSource] != 0) throw new InvalidOperationException("C'Thun attack choice was not consumed before another attack.");
            var held = controller.HandZone.Where(c => c.Card[DiscountHolder] == 1).ToArray();
            var costs = held.Select(c => c.Cost).ToArray();
            controller[Discount]++;
            for (int i = 0; i < held.Length; i++)
                if (controller.Game.History && costs[i] != held[i].Cost)
                    controller.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(held[i].Id,GameTag.COST,held[i].Cost));
            controller[PendingAttackSource] = source.Id;
        }

        internal static void AfterAttack(Game game, Controller controller)
        {
            int id = controller[PendingAttackSource];
            if (id == 0 || game.Resolution.CurrentEffect != null) return;
            controller[PendingAttackSource] = 0;
            if (controller[Generic.AutomaticDecisionTag] != 0)
                game.Resolution.RunAutomaticEffect(game,AttackRecipeKey,controller,game.IdEntityDic[id],null,new TaskStack());
            else AttackRecipe.Process(game,controller,game.IdEntityDic[id],null,new TaskStack());
        }

        internal static void CancelAbilities(Game game)
        {
            // A target prompt can hold a public ability actor separately from its parent card. The list of
            // Old God bodies is OldGodRules.Bodies (the single copy of that knowledge, 2026-12-19 review).
            foreach (var ability in game.IdEntityDic.Values.Where(e => e[GameTag.ZONE] == (int)Zone.PLAY
                && (Catalog.Contains(e.Card.Id) || OldGodRules.Bodies.Any(id => OldGodRules.Catalog(id).Contains(e.Card.Id)))).ToArray())
                ability[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
        }

        internal static bool IsAttackContinuation(EffectFrame parent, EffectFrame child) =>
            child.RecipeKey == AttackRecipeKey && parent.ControllerId == child.ControllerId &&
            EffectFrameRecipes.Resolve(parent.RecipeKey)[parent.NextStep - 1] is AttackTask;
    }
}
