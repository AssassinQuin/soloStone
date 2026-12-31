// 泰坦技能与普通攻击共用动作次数，在回合切换时分开处理疲惫标记。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 泰坦（Titan）：一张有三个技能的随从，每回合用自己的控制者可以用一个技能代替攻击，每个技能一局只能用一次。
    /// <para>规则（Hearthstone Wiki 的 Titan 页，2026-12-12 查；Sargeras, the Destroyer 页补技能和传送门的细节）：</para>
    /// 「Each Titan minion has 3 activated abilities」「Each turn, Titan minions can use 1 of their 3 abilities instead of attacking」
    /// 「Titan minions can only use each ability once」「After a Titan minion has used all 3 abilities, it will be able to attack like
    /// a regular minion」。进场回合就能用：「On the first turn a Titan is in play, the player can immediately use one of its abilities」，
    /// 打出、召唤、放进战场都算——泰坦「effectively have Charge without the Charge keyword」。冻结跳过它的下一次行动
    /// （「Frozen Titan skips its next action」）。被沉默就不能再用但能攻击：用过技能的那一回合同一天再被沉默也不能攻击
    /// （「it already took an action that turn」），一个技能都没用过就被沉默的有召唤失调
    /// （「removing the Titan keyword also removes the Charge that's bundled with it」）。复制保留技能状态、全部用完的复制能立刻攻击
    /// （「When a Titan is copied, the state of its abilities is preserved」「if a Titan that has used all its abilities is copied,
    /// it can attack immediately」）；回手重打、复活都重置（「reverted to its base definition」「A resurrected Titan will be able to
    /// use all of its abilities again」——引擎里复活是照卡面建的新实体，状态本来就在实体上，自然重置）。技能不是法术
    /// （「Titan abilities are not considered spells」，法术伤害不加成，「affected by Lifesteal and Poisonous」，是随从的动作）；
    /// 攻击相关的触发不认它（「Attacking-related triggers … will not trigger for Titans using their abilities」）。被禁止攻击的
    /// 泰坦不能用技能（「Titans can't use their abilities if they are prevented from attacking, by cards like Annoying Fan」）。要目标的技能没有合法目标就不能用，
    /// 有技能没用完的泰坦也不能攻击（「the Titan will be unable to take any action (including not being able to attack)」）。
    /// 风怒照攻击次数算：「A Titan with Windfury can use two abilities … in a single turn」。
    /// <para>引擎里各条落在哪：</para>
    /// 「用哪个技能」是每个技能一个玩家任务（<see cref="Tasks.PlayerTasks.TitanTask"/>，TITAN），在
    /// <see cref="Model.Entities.Controller.Options"/> 里代替攻击列出：有技能没用完的泰坦不列攻击（<see cref="BlocksAttack"/>），
    /// 列没用的那几个技能。「一局一次」记在实体自己的标签 <see cref="Used"/>（位掩码）上；回手、换定义会清掉
    /// （<see cref="Reset"/>，Minion.Reset 和 Generic.ChangeEntity 调），复制照抄（<see cref="CopyState"/>），
    /// 复活是照卡面建的新实体所以自然重置。「每回合一个」和「用完最后一个的那一回合不能再攻击」走引擎自己的攻击账：
    /// 用一个技能记一次本回合攻击数并按上限置召唤失调（<see cref="Use"/>），回合开始照常清零
    /// （Game.MainReady）——进场回合能用是因为列技能不看召唤失调（<see cref="CanUse"/>），风怒的上限
    /// CombatRules.AttackLimit 也因此自动对。冻结、沉默、被禁止攻击：CanUse 查冻结、沉默和 CantAttack，沉默后能不能攻击交回引擎的常规判断
    /// （Minion.Silence 对泰坦调 UpdateAttackReadinessAfterKeywordLoss，没用过技能就被沉默的因此带上召唤失调）。
    /// 「不是法术」：技能不建法术实体、不走 Actions/CastSpell，直接把技能牌的 PowerTask 以泰坦为来源进任务队列
    /// （<see cref="Use"/>）——「随从施放法术之后」的 AFTER_CAST 事件只在从手里打法术那一条路上发（Actions/PlayCard），
    /// 这里自然没有；法术伤害、施放计数、墓地都碰不到它。要目标的技能照牌的目标要求列（Options 里走 GetTargets），
    /// 没有合法目标就不列，任务也校验非空（<see cref="Tasks.PlayerTasks.TitanTask.IsValid"/>）。
    /// 泰坦不进随机和发现池（「Titans can't be randomly summoned, transformed into, Discovered, or generated」），
    /// 由 <see cref="DeckbuildingRules.NeverGenerated"/> 认。
    /// 「随从用了泰坦技能之后」（Eonar, the Life-Binder、Aman'Thul、Yogg-Saron, Unleashed 的卡面）是一个只认自己的触发：
    /// 技能结算完、泰坦还在场上时发 <see cref="Model.Events.AfterTitanAbilityEvent"/>（TriggerManager.AfterTitanAbilityTrigger），
    /// 卡挂在 card.Power.Trigger 上（<see cref="AfterAbility"/>，TriggerSource.SELF）。「一个技能造成伤害时」：
    /// 伤害是随从的动作（Wiki「Titan abilities are instead considered actions of the minion, and are affected by
    /// Lifesteal and Poisonous」——引擎的伤害路径读来源随从的 LIFESTEAL/POISONOUS 标签，技能牌以泰坦为来源就直接生效），
    /// 「not increased by Spell Damage」（DamageTask 默认不加法术伤害），「A Titan will break Stealth if it uses an ability
    /// that deals damage」——潜行按本回合伤害记录里的泰坦来源揭掉，揭法和攻击同一处（PermanentStealthRules 的常驻潜行不揭）。
    /// </summary>
    internal static class TitanRules
    {
        // 用过的技能，按 Card.TitanAbilities 的下标做位掩码。照 OldGodRules.Used 的写法（32700 起是它们自留的内部标签）。
        internal const GameTag Used = (GameTag)32703;
        private const GameTag LastAbilityAction = (GameTag)32713;

        /// <summary>在双方攻击计数归零前解除泰坦技能造成的疲惫，保留已用技能与普通攻击造成的疲惫。</summary>
        internal static void ResetAbilityExhaustion(Minion source)
        {
            if (!IsTitan(source.Card) || !source.NativeTags.TryGetValue(LastAbilityAction, out int action)) return;
            source.NativeTags.Remove(LastAbilityAction);
            // 风怒允许泰坦在最后一次技能后继续普通攻击，那次攻击不能被当作技能刷新。
            if (HasAbilities(source) && action == source.NumAttacksThisTurn)
                source.IsExhausted = false;
        }

        internal static bool IsTitan(Card card) => card != null && card.TitanAbilities != null && card.TitanAbilities.Length > 0;

        /// <summary>还没用的技能下标（沉默的泰坦没有：Wiki「Silenced Titans can't use abilities」）。</summary>
        internal static System.Collections.Generic.List<int> Available(Minion source)
        {
            var left = new System.Collections.Generic.List<int>();
            if (source.IsSilenced || !IsTitan(source.Card)) return left;
            for (int i = 0; i < source.Card.TitanAbilities.Length; i++)
                if ((source[Used] & (1 << i)) == 0) left.Add(i);
            return left;
        }

        internal static bool HasAbilities(Minion source) => !source.IsSilenced && IsTitan(source.Card);

        /// <summary>还有技能没用完：这样的泰坦不列攻击（Options 的攻击段），列技能。全部用完、或被沉默，就照普通随从攻击。</summary>
        internal static bool BlocksAttack(Minion source) => HasAbilities(source) && Available(source).Count > 0;

        /// <summary>现在能不能用 source 的一个技能：回合、场面、冻结、本回合的动作数都查。i 是 Card.TitanAbilities 的下标。</summary>
        internal static bool CanUse(Controller owner, Minion source, int index)
        {
            return owner != null && source != null
                && source.Game == owner.Game && owner.Game.CurrentPlayer == owner && owner.Game.State == State.RUNNING
                && owner.Game.Step == Step.MAIN_ACTION && owner.Game.Player1.Choice == null && owner.Game.Player2.Choice == null
                && !owner.Game.Resolution.HasSuspendedEffect && source.Controller == owner && source.Zone == owner.BoardZone
                && owner.Game.IdEntityDic.TryGetValue(source.Id, out var actual) && ReferenceEquals(source, actual)
                && !source.IsDead && !source.IsFrozen && !source.Untouchable && !source.CantAttack
                && source.NumAttacksThisTurn < CombatRules.AttackLimit(source)
                && index >= 0 && index < (source.Card.TitanAbilities?.Length ?? 0)
                && (source[Used] & (1 << index)) == 0;
            // 注意不查 IsExhausted：进场回合（照常带着召唤失调）也要能用，Wiki「On the first turn a Titan is in play…」。
            // 查 CantAttack：被禁止攻击的泰坦不能用技能，Wiki「Titans can't use their abilities if they are prevented from attacking」。
        }

        /// <summary>
        /// 用一个技能：先记账（这一局用过、这一回合的动作花掉），再把技能牌的 PowerTask 以泰坦为来源进队列。
        /// 技能牌不建实体、不进任何区域：没有施法事件、没有施放记录、不算法术，Wiki「not considered spells」。
        /// </summary>
        internal static bool Use(Controller owner, Minion source, int index, ICharacter target)
        {
            if (!CanUse(owner, source, index)) return false;
            Card ability = Cards.FromId(source.Card.TitanAbilities[index]);
            if (ability == null || ability.Power?.PowerTask == null) return false;
            // 要目标的技能不能没有目标就放（Actions/CastSpell 那条路也这么挡）。
            if (ability.MustHaveTargetToPlay && target == null) return false;
            owner.Game.Facts.AcceptPlayerAction(source);
            owner.NumOptionsPlayedThisTurn++;
            source[Used] |= 1 << index;
            // 这就是泰坦这一回合的「攻击」：动作数加一，到了上限就召唤失调（和 OldGodRules 的技能同一步）。
            source.NumAttacksThisTurn++;
            source.NativeTags[LastAbilityAction] = source.NumAttacksThisTurn;
            source.IsExhausted = source.NumAttacksThisTurn >= CombatRules.AttackLimit(source);
            var game = owner.Game;
            // 技能前的伤害记录位置：「用了造成伤害的技能」按这之后有没有泰坦做来源的伤害判（同 CthunRules.OnBoardDamage）。
            long damageBefore = game.HistoryFacts.Query.Damage().LastOrDefault()?.Sequence ?? -1;
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, source.Id, ability.Id, -1, target?.Id ?? 0));
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Enqueue(ability.Power.PowerTask, owner, source, target);
                game.ProcessTasks();
                game.DeathProcessingAndAuraUpdate();
            }
            finally
            {
                game.TaskQueue.EndEvent();
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
            // 「A Titan will break Stealth if it uses an ability that deals damage」（Wiki 的 Titan 页）：伤害记录里有
            // 这个泰坦做来源的一笔就揭（生命偷取、剧毒由 Character.TakeDamage 按随从来源自己结，不用这里动手）；
            // 常驻潜行不揭（和 Attack 的揭法同一处规则）。
            if (source.Zone == owner.BoardZone && source.HasStealth && !PermanentStealthRules.Keeps(source)
                && game.HistoryFacts.Query.Damage().Any(f => f.Sequence > damageBefore && f.SourceId == source.Id))
                source.HasStealth = false;
            // 「随从用了泰坦技能之后」（After this uses an ability）：技能结算完、泰坦还在场上时发事件。
            // 选项实体自己挂起的选择（发现之类）排在 Choice 的链上，回答完上一个自然轮到。
            if (source.Zone == owner.BoardZone)
            {
                game.TaskQueue.StartEvent();
                try
                {
                    game.TriggerManager.OnAfterTitanAbilityTrigger(source);
                    game.ProcessTasks();
                    game.DeathProcessingAndAuraUpdate();
                }
                finally { game.TaskQueue.EndEvent(); }
            }
            return true;
        }

        /// <summary>
        /// 「随从用了泰坦技能之后」（Eonar, the Life-Binder / Aman'Thul / Yogg-Saron, Unleashed 的卡面）：
        /// 卡写 card.Power = new Power { Trigger = TitanRules.AfterAbility(task) }；TriggerSource.SELF 只认自己用的技能。
        /// </summary>
        internal static Trigger AfterAbility(ISimpleTask task)
            => new Trigger(TriggerType.AFTER_TITAN_ABILITY) { TriggerSource = TriggerSource.SELF, SingleTask = task };

        /// <summary>离开战场（回手、洗回牌库、换定义）时清掉用过的记录：Wiki，回手重打、复活都是全新三个技能。</summary>
        internal static void Reset(IPlayable body)
        {
            body.NativeTags.Remove(Used);
            body.NativeTags.Remove(LastAbilityAction);
        }

        /// <summary>复制照抄用过的记录（Wiki「When a Titan is copied, the state of its abilities is preserved」），动作数是新实体的。</summary>
        internal static void CopyState(IPlayable source, IPlayable copy)
        {
            if (!IsTitan(source.Card)) return;
            copy[Used] = source[Used];
            copy.NativeTags.Remove(LastAbilityAction);
            if (copy is Minion body) body.NumAttacksThisTurn = 0;
        }

        /// <summary>全部用完的复制上场就能攻击（Wiki「if a Titan that has used all its abilities is copied, it can attack immediately」）。</summary>
        internal static void FinishCopy(IPlayable copy)
        {
            if (copy is Minion body && body.Zone == body.Controller.BoardZone && HasAbilities(body)
                && Available(body).Count == 0 && body.Controller == body.Game.CurrentPlayer) body.IsExhausted = false;
        }
    }
}
