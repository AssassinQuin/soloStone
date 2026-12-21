using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Opt-in hand schedules. State lives in existing payload tags and exported enchantments.</summary>
    public static class HandTimelineRules
    {
        // 手牌时间线的续接种类由卡侧声明（卡在自己的注册里申报，引擎不点卡牌 ID）：
        // - DeclareFire(actor, burst)：燃烧机制（毁灭凤凰 CATA_EVENT_001 一类）申报——actor 是点到手牌卡上的
        //   燃烧附魔（CATA_EVENT_001e），burst 是烧尽后爆出的随从（毁灭凤凰就是源卡自己）。
        //   应在 EVENT/DestructivePhoenix.cs 的注册里申报。
        // - DeclareEscrow(arm, back)：押送归还机制（Runi 时空守护者 TIME_EVENT_998 一类）申报——arm 是把手牌
        //   随从押进暂存区的附魔（TIME_EVENT_998e1），back 是归还时挂上的附魔（TIME_EVENT_998e2）。
        //   应在 EVENT/RuniTemporalGuardian.cs 的注册里申报。
        // 未申报时：一切「是否燃烧 / 是否押送」的判读都为否（即旧 id 判别的 else 分支）；
        // Ignite / SendMinions 没有可挂的附魔会直接抛错——这两个入口必须先有申报。
        private static Card _fireActor, _fireBurst, _escrowArm, _escrowBack;

        /// <summary>卡侧申报：燃烧附魔与烧尽后爆出的随从。</summary>
        public static void DeclareFire(string actorId, string burstId)
        {
            _fireActor = Require(actorId); _fireBurst = Require(burstId);
        }

        /// <summary>卡侧申报：押送附魔与归还附魔。</summary>
        public static void DeclareEscrow(string armId, string backId)
        {
            _escrowArm = Require(armId); _escrowBack = Require(backId);
        }

        private static Card Require(string id)
        {
            var card = Cards.FromId(id);
            if (card == null) throw new ArgumentException($"Unknown card id for a HandTimelineRules declaration: {id}.");
            return card;
        }

        private static Card FireActor() => _fireActor ?? throw new InvalidOperationException("Fire actor enchantment is not declared: the card's registration must call HandTimelineRules.DeclareFire.");
        private static Card FireBurst() => _fireBurst ?? throw new InvalidOperationException("Fire burst minion is not declared: the card's registration must call HandTimelineRules.DeclareFire.");
        private static Card EscrowArm() => _escrowArm ?? throw new InvalidOperationException("Escrow arm enchantment is not declared: the card's registration must call HandTimelineRules.DeclareEscrow.");
        private static Card EscrowBack() => _escrowBack ?? throw new InvalidOperationException("Escrow back enchantment is not declared: the card's registration must call HandTimelineRules.DeclareEscrow.");

        public const int RuniKey = 121676;
        private const GameTag FireBoundary = PayloadRules.Generation;
        public static bool IsBurning(IPlayable card) => card.AppliedEnchantments?.Any(e => e.Card == _fireActor) == true;
        internal static void CopyFire(Enchantment source, Enchantment target)
        {
            if (source.Card != _fireActor) return;
            target[FireBoundary] = source[FireBoundary];
            target[GameTag.TAG_SCRIPT_DATA_NUM_2] = source[GameTag.TAG_SCRIPT_DATA_NUM_2];
        }
        internal static void TransferTransform(IPlayable source, IPlayable target)
        {
            foreach (var actor in source.AppliedEnchantments?.Where(e => e.Card == _fireActor).ToArray() ?? Array.Empty<Enchantment>())
            {
                source.AppliedEnchantments.Remove(actor);
                if (target.AppliedEnchantments == null) target.AppliedEnchantments = new System.Collections.Generic.List<Enchantment>();
                target.AppliedEnchantments.Add(actor);
                actor.RebindCardStateTarget(target);
            }
        }
        internal static bool IsReturning(IPlayable card) => card[PayloadRules.Key] == RuniKey && card[PayloadRules.Stored] == 0;

        public static void SendMinions(IPlayable source)
        {
            var owner = source.Controller;
            var cards = owner.HandZone.Where(c => c is Minion).ToArray();
            if (cards.Length == 0) return;
            var actor = Enchantment.GetInstance(owner, source, owner, EscrowArm());
            TurnQueueRules.Arm(actor, owner, 2);
            using (owner.HandZone.BeginCardStateMutation())
                for (int i = 0; i < cards.Length; i++)
                {
                    var card = cards[i];
                    CardStateBoundary.EnrollAttachments(card);
                    // Leaving hand extinguishes fire, but escrow preserves other held modifiers.
                    foreach (var fire in card.AppliedEnchantments?.Where(e => e.Card == _fireActor).ToArray() ?? Array.Empty<Enchantment>()) fire.Remove();
                    owner.HandZone.DetachForEscrow(card);
                    PayloadRules.Retain(actor, RuniKey, card);
                    card[PayloadRules.Value] = i;
                    owner.SetasideZone.Add(card);
                }
        }

        internal static void ControllerStart(Controller owner)
        {
            foreach (var actor in owner.AppliedEnchantments?.Where(e => e.Card == _escrowArm).ToArray() ?? Array.Empty<Enchantment>())
            {
                if (!TurnQueueRules.Tick(actor)) continue;
                if (owner.Game.History) owner.Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, actor.Id, "", -1, 0));
                using (owner.HandZone.BeginCardStateMutation())
                    foreach (var card in PayloadRules.Entries(actor, RuniKey).OrderBy(c => c[PayloadRules.Value]))
                    {
                        if (card.Zone != owner.SetasideZone || card.Controller != owner) { PayloadRules.Remove(card); continue; }
                        card[PayloadRules.Owner] = 0;
                        owner.SetasideZone.Remove(card);
                        card[PayloadRules.Stored] = 0;
                        card[GameTag.ZONE] = (int)Zone.HAND;
                        if (Generic.AddHandPhase(owner, card))
                            Generic.AddEnchantmentBlock(owner.Game, EscrowBack(), actor, card);
                        card[PayloadRules.Key] = 0; card[PayloadRules.Value] = 0;
                    }
                actor.Remove();
                if (owner.Game.History) owner.Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }

        public static void Ignite(IPlayable source, IPlayable card)
        {
            if (card == null || card.Controller != source.Controller || card.Zone != source.Controller.HandZone || IsBurning(card)) return;
            CardStateBoundary.EnrollAttachments(card);
            var actor = Enchantment.GetInstance(card.Controller, source, card, FireActor());
            actor[FireBoundary] = -1;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_2] = 3;
        }

        internal static void ControllerEnd(Controller owner)
        {
            // Freeze this boundary's actors: discard reactions may create new schedules.
            var actors = owner.HandZone.SelectMany(c => c.AppliedEnchantments ?? Enumerable.Empty<Enchantment>())
                .Where(e => e.Card == _fireActor).ToArray();
            foreach (var actor in actors)
            {
                if (actor.Target is not IPlayable card || card.Zone != owner.HandZone || card.Controller != owner ||
                    card.AppliedEnchantments?.Contains(actor) != true || actor[FireBoundary] == owner.Game.Turn) continue;
                actor[FireBoundary] = owner.Game.Turn;
                if (--actor[GameTag.TAG_SCRIPT_DATA_NUM_2] > 0) continue;
                if (owner.Game.History) owner.Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, actor.Id, "", -1, 0));
                Generic.DiscardBlock(owner, card);
                owner.Game.DeathProcessingAndAuraUpdate();
                if (!owner.BoardZone.IsFull)
                    Generic.SummonBlock(owner.Game, (Minion)Entity.FromCard(owner, FireBurst()), -1, actor);
                owner.Game.DeathProcessingAndAuraUpdate();
                if (owner.Game.History) owner.Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }
    }
}
