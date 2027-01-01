// 古神技能的可用性、选择与结算，供玩家动作枚举和实际激活共用。
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    public static class OldGodRules
    {
        private const GameTag Used = (GameTag)32700, FreeTurn = (GameTag)32701, DeathrattleSummonDelta = (GameTag)32702;
        public static bool IsInternalTag(GameTag tag) => tag == Used || tag == FreeTurn || tag == DeathrattleSummonDelta;
        // Keep historical definitions immutable; only live/printed differences need additional saved state.
        internal static void RecordSummon(Minion minion)
        {
            int delta = (minion.HasDeathrattle ? 1 : 0) - (minion.Card.Deathrattle ? 1 : 0);
            if (delta != 0) minion.Controller[DeathrattleSummonDelta] += delta;
        }
        internal static int DeathrattleSummons(Controller owner) => owner[DeathrattleSummonDelta] +
            owner.Game.HistoryFacts.Query.Summons().Count(f => f.ControllerId == owner.Id && f.Definition.ReadDefinition().Deathrattle);
        public static OfflinePoolFilter Pool => OfflinePoolFilter.Random(type: CardType.MINION, keyword: (GameTag)4754);
        // 古神本体的清单只有这一份（哪四只是古神是这里的知识，Catalog 的键）；别处要全体本体从 Bodies 取，
        // 不许再抄一份（CthunRules.CancelAbilities 里平铺的第二份已经删掉）。
        public static readonly string[] Bodies = { "BE_009", "BE_013", "BE_017", "BE_784" };
        // 哪只古神的技能在四技能全触发后翻倍是卡自己的声明（克苏恩，帝国之眼的文本「本随从的技能翻四倍」）：
        // 卡文件里 DeclareQuadruples，规则按 ID 认（实体的定义是登记实例的同 ID 克隆，声明表按引用收不住，
        // 见 Actions/ActivatableRules 的注）。
        private static readonly HashSet<string> Quadruplers = new HashSet<string>();
        public static void DeclareQuadruples(Card card) => Quadruplers.Add(card.Id);
        public static string[] Catalog(string id) => id switch {
            "BE_009" => new[] { "BE_009t1", "BE_009t2", "BE_009t3", "BE_009t4" },
            // BE_013 的场上分支是 t3（真局 1225-01 的分支记录；t6 是同卡旧 dbf 的凝视，
            // CthunRules.Resolve 两个 id 都认，目录只出 t3 这一份）。
            "BE_013" => new[] { "BE_013t1", "BE_013t2", "BE_013t3", "BE_013t4" },
            "BE_017" => new[] { "BE_017t3", "BE_017t5", "BE_017t6", "BE_017t4" },
            "BE_784" => new[] { "BE_784t1", "BE_784t3", "BE_784t2", "BE_784t4" },
            _ => Array.Empty<string>()
        };
        private static string[] Available(Minion source) => Catalog(source.Card.Id).Where((id,i) =>
        {
            if ((source[Used] & (1 << i)) != 0) return false;
            if (source.Card.Id != "BE_017") return true;
            var board = source.Controller.BoardZone;
            // 恩佐斯的召唤需要空位才能发现并召唤。恩佐斯的大军在满场时仍可发动。
            if (i == 0) return !board.IsFull;
            if (i == 1) return true;
            return board.Any(m => m.Id != source.Id && !m.IsDead && !m.Untouchable
                && (i == 2 || m.HasDeathrattle));
        }).ToArray();
        public static int UsedAbilities(Minion source) => source[Used];
        // 重演认回的掩码校正：同卡复制体在记录里不可分辨，认回时掩码可能配错格。记录点名的分支在
        // 这只身上已用、在同卡兄弟身上未用时交换两只的掩码，让记录的分支可答。交换的是整个掩码，
        // 两只的已用总数不变；找不到能让分支可用的兄弟就原样返回 false。
        public static bool SwapUsedMask(Minion source, string abilityId)
        {
            int index = Array.IndexOf(Catalog(source.Card.Id), abilityId);
            if (index < 0 || !HasAbilities(source) || (source[Used] & (1 << index)) == 0) return false;
            foreach (var sibling in source.Controller.BoardZone.Where(m =>
                m != source && m.Card.Id == source.Card.Id && HasAbilities(m) && (m[Used] & (1 << index)) == 0))
            {
                int swap = source[Used]; source[Used] = sibling[Used]; sibling[Used] = swap;
                return true;
            }
            return false;
        }
        public static bool HasAbilities(Minion source) => !source.IsSilenced && Catalog(source.Card.Id).Length != 0;
        public static bool BlocksAttack(Minion source) => HasAbilities(source) && source[Used] != 15;
        public static bool CanActivate(Controller owner, Minion source) => owner != null && source != null
            && source.Game == owner.Game && owner.Game.CurrentPlayer == owner && owner.Game.State == State.RUNNING
            && owner.Game.Step == Step.MAIN_ACTION && owner.Game.Player1.Choice == null && owner.Game.Player2.Choice == null
            && !owner.Game.Resolution.HasSuspendedEffect && source.Controller == owner && source.Zone == owner.BoardZone
            && owner.Game.IdEntityDic.TryGetValue(source.Id,out var actual) && ReferenceEquals(source,actual)
            && HasAbilities(source) && Available(source).Length != 0 && !source.CantAttack && !source.IsDead && !source.Untouchable && !source.IsFrozen
            && source.NumAttacksThisTurn < CombatRules.AttackLimit(source);

        public static bool Activate(Controller owner, Minion source)
        {
            if (!CanActivate(owner,source)) return false;
            owner.Game.Facts.AcceptPlayerAction(source);
            owner.NumOptionsPlayedThisTurn++;
            var recipe = source.Card.Id switch {
                "BE_013" => CthunRules.OnBoardRecipe,
                "BE_017" => NzothDreamsEnd.Abilities,
                "BE_784" => YshaarjTitanBane.Abilities,
                "BE_009" => MastermindYoggSaron.Abilities,
                _ => throw new InvalidOperationException("Unknown Old God.")
            };
            recipe.Process(owner.Game,owner,source,source,new TaskStack());
            return true;
        }

        internal static SuspendableTask Recipe(string key, params ISimpleTask[] tasks) => StateTaskList.Suspendable(key,
            new ISimpleTask[] {
                new DiscoverThenContinueTask((g,c,s,stack) => Available((Minion)s).Select(Cards.FromId).ToArray()),
                new CustomTask((g,c,s,t,stack) => {
                    var body = (Minion)s; var ability = stack.Playables.Last();
                    stack.Number1 = Array.IndexOf(Catalog(s.Card.Id),ability.Card.Id);
                    stack.Number2 = ability.Id;
                    // 四技能全触发后的「变为四倍」是 ×4（BE_013 卡面「本随从的技能效果变为四倍」；wiki 的
                    // article_notes 四个四倍数值 Glare 20／Wrath 24／Domain +8/+8／Servants 8/8 都是 4 倍）。
                    // 旧的 3 是 ×3 的误读（tracker E33：×3/×4 分支一直没有真实用例），CthunRules.Resolve 的
                    // 数值都按乘数走，3 改 4 一次到位。
                    stack.Number3 = Quadruplers.Contains(s.Card.Id) && CthunRules.Progress(c) == 15 ? 4 : 1;
                    s[Used] |= 1 << stack.Number1;
                    if (s[FreeTurn] == g.Turn + 1) body.NumAttacksThisTurn++;
                    else s[FreeTurn] = g.Turn + 1;
                    body.IsExhausted = body.NumAttacksThisTurn >= CombatRules.AttackLimit(body);
                    c.SetasideZone.Remove(ability); ability[GameTag.ZONE] = (int)Zone.PLAY;
                    if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ability));
                    stack.Playables.Clear();
                })
            }.Concat(tasks).Concat(new ISimpleTask[] { new CustomTask((g,c,s,t,stack) =>
                g.IdEntityDic[stack.Number2][GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME) }).ToArray());

        internal static SuspendableTask Branch(string key, int index, params ISimpleTask[] tasks) => StateTaskList.Suspendable(key,
            new ISimpleTask[] { new CustomTask((g,c,s,t,stack) => stack.Number = stack.Number1),
                new NumberConditionTask(index,RelaSign.EQ),
                new FlagTask(false, SabberStoneCore.EffectSystem.EffectContext.Task(_ => TaskState.STOP)) }.Concat(tasks).ToArray());

        internal static CustomTask Power(Action<Game,Controller,IEntity,IPlayable,TaskStack> effect, bool targeted = false) => new CustomTask((g,c,s,t,stack) => {
            var ability = g.IdEntityDic[stack.Number2];
            var target = targeted ? stack.Playables.LastOrDefault() : null;
            if (g.History) {
                g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER,ability.Id,"",-1,target?.Id ?? 0));
                if (target != null) g.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.TARGET,
                    Info = new System.Collections.Generic.List<int> { target.Id } });
            }
            try { effect(g,c,s,t,stack); g.DeathProcessingAndAuraUpdate(); }
            finally { if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.BlockEnd()); }
        });

        internal static void Reset(IPlayable body) { body.NativeTags.Remove(Used); body.NativeTags.Remove(FreeTurn); }
        internal static void CopyState(IPlayable source, IPlayable copy) {
            if (Catalog(source.Card.Id).Length == 0) return;
            copy[Used] = source[Used]; copy.NativeTags.Remove(FreeTurn);
            if (copy is Minion body) body.NumAttacksThisTurn = 0;
        }

        internal static void FinishCopy(IPlayable copy) {
            if (copy is Minion body && body.Zone == body.Controller.BoardZone && HasAbilities(body)
                && body[Used] == 15 && body.Controller == body.Game.CurrentPlayer) body.IsExhausted = false;
        }

    }
}
