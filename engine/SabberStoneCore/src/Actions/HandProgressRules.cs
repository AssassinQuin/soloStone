using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Model
{
    // OwnerSpells：持有者每施放一个法术前进一格；OwnerTurnEnds：持有者每个回合结束前进一格；
    // FriendlyDeaths：持有者的随从每死去一个前进一格（注能，Infuse）；
    // HigherCostPlayed：持有者打出一张费用更高的牌就完成（腐化，Corrupt）。
    public enum HandProgressMode { OwnerSpells, OwnerTurnEnds, FriendlyDeaths, HigherCostPlayed }
}

namespace SabberStoneCore.Actions
{
    public sealed class HandProgressDefinition
    {
        public string TargetId { get; }
        public int Initial { get; }
        public HandProgressMode Mode { get; }
        public HandProgressDefinition(string targetId, int initial, HandProgressMode mode)
        {
            if (initial <= 0 || string.IsNullOrEmpty(targetId) || !Enum.IsDefined(typeof(HandProgressMode), mode))
                throw new ArgumentException("Invalid hand progress definition.");
            TargetId = targetId; Initial = initial; Mode = mode;
        }
    }

    public static class HandProgressRules
    {
        internal const GameTag Residence = (GameTag)31140;
        public const GameTag PrivateAttachmentTarget = (GameTag)31141;
        private const GameTag LastEnd = (GameTag)31142;
        internal const GameTag HeldForm = (GameTag)31143;
        // 有卡用这两种进度（注能、腐化）：没有就什么都不做，死亡结算和每次打出之后都会走到这里。
        internal static bool HasFriendlyDeaths { get; private set; }
        internal static bool HasHigherCostPlayed { get; private set; }
        // 卡表加载后按卡上的 HandProgress 声明算一次，结果确定且不依赖配置构造顺序。
        internal static void UseDeclarations(IEnumerable<Card> cards)
        {
            HasFriendlyDeaths = false;
            HasHigherCostPlayed = false;
            foreach (var card in cards)
            {
                if (card.HandProgress == null) continue;
                if (card.HandProgress.Mode == HandProgressMode.FriendlyDeaths) HasFriendlyDeaths = true;
                else if (card.HandProgress.Mode == HandProgressMode.HigherCostPlayed) HasHigherCostPlayed = true;
            }
        }
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31140 && (int)tag <= 31143;
        private static bool InHand(IPlayable card) => card != null && card.Zone == card.Controller.HandZone &&
            card.Game.IdEntityDic.TryGetValue(card.Id, out var actual) && ReferenceEquals(actual, card);

        public static void OnHandEntry(IPlayable card, bool freshResidence)
        {
            var definition = card?.Card.HandProgress;
            if (definition == null || !InHand(card) || !freshResidence) return;
            if (card.Card[GameTag.TAG_SCRIPT_DATA_NUM_1] != definition.Initial)
                throw new InvalidOperationException("Hand progress must start at the exported counter.");
            card[Residence] = checked(card[Residence] + 1);
            card[PrivateAttachmentTarget] = card.Id;
            card[LastEnd] = 0;
            card[GameTag.TAG_SCRIPT_DATA_NUM_1] = definition.Initial;
        }

        public static (int EntityId, int ResidenceGeneration)[] CaptureCast(Spell spell)
        {
            if (spell == null || !spell.Game.IdEntityDic.TryGetValue(spell.Id, out var actual) || !ReferenceEquals(actual, spell))
                return Array.Empty<(int, int)>();
            return spell.Controller.HandZone.Where(c => c.Id != spell.Id && c.Card.HandProgress?.Mode == HandProgressMode.OwnerSpells)
                .Select(c => (c.Id, c[Residence])).ToArray();
        }

        public static void CompleteCast(Controller controller, (int EntityId, int ResidenceGeneration)[] candidates,
            HistoryCastKind kind, HistoryCastOutcome outcome)
        {
            if (controller == null || candidates == null) return;
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (!controller.Game.IdEntityDic.TryGetValue(candidate.EntityId, out var card) ||
                    card.Controller != controller || !InHand(card) || card[Residence] != candidate.ResidenceGeneration ||
                    card.Card.HandProgress?.Mode != HandProgressMode.OwnerSpells) continue;
                // Each resolution owns its cohort; consume before callbacks without overwriting an outer cast.
                candidates[i] = default;
                if (kind == HistoryCastKind.Player && outcome == HistoryCastOutcome.Completed) Advance(card);
            }
        }

        public static void CaptureControllerEnd(Controller controller)
        {
            if (controller == null || controller.Game.CurrentPlayer != controller) return;
            var held = controller.HandZone.Where(c => c.Card.HandProgress?.Mode == HandProgressMode.OwnerTurnEnds)
                .Select(c => (c.Id, Generation: c[Residence])).ToArray();
            foreach (var entry in held)
                if (controller.Game.IdEntityDic.TryGetValue(entry.Id, out var card) && card.Controller == controller &&
                    InHand(card) && card[Residence] == entry.Generation && card.Card.HandProgress?.Mode == HandProgressMode.OwnerTurnEnds &&
                    card[LastEnd] != controller.Game.Turn + 1)
                {
                    card[LastEnd] = controller.Game.Turn + 1;
                    Advance(card);
                }
        }

        private static void Advance(IPlayable card)
        {
            int remaining = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (remaining <= 0) return;
            card[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining - 1;
            if (remaining == 1) Upgrade(card);
        }

        /// <summary>
        /// 注能（Infuse）：一批随从死去之后调用，<paramref name="owners"/> 里一个持有者出现一次就是它的一个随从死去了。
        /// 规则（Hearthstone Wiki 的 Infuse 页，2026-12-12 查）：卡在手里时，友方随从每死去一个，注能的数字减一；
        /// 减到 0 这张卡变成「已注能」的那一张（换一张卡，见 <see cref="Upgrade"/>），保留手里的附魔；已注能的卡不会变回去
        /// （洗回牌库再抽到也是）；没注满的卡离开手牌再回来，数字从头数（见 <see cref="OnHandEntry"/>）。
        /// 只在这里数，别处不用再写判断。
        /// </summary>
        public static void AfterMinionDeaths(System.Collections.Generic.IEnumerable<Controller> owners)
        {
            // 没有卡用这一种进度就什么都不做：死亡结算每批都会走到这里。
            if (owners == null || !HasFriendlyDeaths) return;
            foreach (var owner in owners)
            {
                // 先取快照：倒数到头的卡在手里换成另一张，手牌在这中间会变。
                var held = owner.HandZone.Where(c => c.Card.HandProgress?.Mode == HandProgressMode.FriendlyDeaths).ToArray();
                foreach (var card in held) Advance(card);
            }
        }

        /// <summary>
        /// 腐化（Corrupt）：一张牌打出之后调用。规则（Hearthstone Wiki 的 Corrupt 页，2026-12-12 查）：手里费用比打出的这张低的腐化牌，
        /// 变成腐化版；两边都看当时的费用（打出的那张被减过费就按减过的算，腐化牌自己被减过费也更容易腐化）；保留手里的附魔。
        /// </summary>
        public static void AfterCardPlayed(Controller controller, IPlayable played, int playedCost)
        {
            if (controller == null || played == null || !HasHigherCostPlayed) return;
            var held = controller.HandZone.Where(c => c.Card.HandProgress?.Mode == HandProgressMode.HigherCostPlayed).ToArray();
            foreach (var card in held)
            {
                if (playedCost <= card.Cost) continue;
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                TransformKeepingEnchantments(card, Cards.FromId(card.Card.HandProgress.TargetId));
            }
        }

        public static IPlayable Upgrade(IPlayable card)
        {
            var definition = card?.Card.HandProgress;
            if (definition == null || !InHand(card) || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return card;
            return TransformKeepingEnchantments(card, Cards.FromId(definition.TargetId));
        }

        /// <summary>
        /// 把手里的一张卡换成另一张（注能、腐化到数，熔锻），保留手里的附魔。只在手牌里做，条件由调用方判好。
        /// </summary>
        public static IPlayable TransformKeepingEnchantments(IPlayable card, Card target)
        {
            if (!InHand(card) || target == null) return card;
            var old = card.Card; var c = card.Controller;
            // Enrollment belongs to the entity, including attachments granted by its new definition.
            card[PrivateAttachmentTarget] = card.Id;
            // Detach hand auras before resetting local costs; their current conditions reapply to the target.
            c.HandZone.Auras.ForEach(a => a.DeApply(card));
            var attachments = card.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
            int generation = attachments.Any(e => e.Power?.RetainInHeldForm == true) ? checked(card[Residence] + 1) : 0;
            // 保留手里的附魔（Hearthstone Wiki 的 Infuse、Corrupt、Forge 三页都写着：手里升级的卡保留手里的附魔）。
            // 费用上的：重置费用会把它们清掉，所以先记下现在比印出来的费用差多少，变形以后照这个差补回去（手牌光环不算在内，它们自己会重新算）。
            // 攻血上的附魔本来就在下面重放的那一段里。
            int keptCostDelta = CostRules.PersistentCost((Playable)card) - old.Cost;
            ((Playable)card).ResetCost();
            foreach (var tag in old.Tags.Keys.Except(target.Tags.Keys).ToArray())
                if (tag != GameTag.COST && card.NativeTags.ContainsKey(tag)) card[tag] = 0;
            // Cross-type Temporary transfer removes its helper from the old attachment list.
            var retained = card.AppliedEnchantments?.ToList();
            var result = Generic.ChangeEntityBlock(c, card, target, false);
            // Cross-type ChangeEntity constructs a new CLR object with the same registry identity.
            result.AppliedEnchantments = retained;
            foreach (var e in attachments.Where(e => result.AppliedEnchantments?.Contains(e) == true)) e.RebindCardStateTarget(result);
            if (keptCostDelta != 0)
                SabberStoneCore.Enchants.Cost.Effect(keptCostDelta < 0 ? SabberStoneCore.Enchants.EffectOperator.SUB
                    : SabberStoneCore.Enchants.EffectOperator.ADD, Math.Abs(keptCostDelta)).ApplyTo((Playable)result);
            result[Residence] = generation; result[LastEnd] = 0;
            if (generation != 0) result[HeldForm] = 1;
            result[GameTag.TAG_SCRIPT_DATA_NUM_1] = target[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (target.Type == CardType.MINION && result is Minion minion)
            {
                result.NativeTags.Remove(GameTag.ATK); result.NativeTags.Remove(GameTag.HEALTH);
                minion.AttackDamage = target.ATK; minion.BaseHealth = target.Health;
                foreach (var attachment in attachments)
                {
                    var enchant = attachment.Card.Power?.Enchant;
                    if (enchant == null) continue;
                    for (int i = 0; i < enchant.Effects.Length; i++)
                    {
                        var effect = enchant.Effects[i];
                        if (effect.Tag != GameTag.ATK && effect.Tag != GameTag.HEALTH) continue;
                        if (enchant.UseScriptTag && i < 2)
                            effect = effect.ChangeValue(i == 1 && attachment.ScriptTag2 >= 0 ? attachment.ScriptTag2 : attachment.ScriptTag1);
                        // Expiry already follows this entity id; replaying must not register it twice.
                        effect.ApplyTo(result);
                    }
                }
            }
            // Explicit old-only zeros belong to this opt-in transform, not unrelated legacy changes.
            if (c.Game.History)
            {
                var change = c.Game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().Last(e => e.Entity.Id == result.Id);
                foreach (var tag in old.Tags.Keys.Union(target.Tags.Keys)) change.Entity.Tags[tag] = target[tag];
                change.Entity.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = result[GameTag.TAG_SCRIPT_DATA_NUM_1];
                change.Entity.Tags[GameTag.COST] = result.Cost;
                if (result is Minion current)
                { change.Entity.Tags[GameTag.ATK] = current.AttackDamage; change.Entity.Tags[GameTag.HEALTH] = current.BaseHealth; }
                change.Entity.Tags[GameTag.CARD_ALTERNATE_COST] = (int)CostRules.PaymentKind(result);
            }
            CostRules.RefreshHandAuras(c.Game);
            return result;
        }

        internal static void CopyState(IPlayable source, IPlayable copy)
        {
            if (copy.Card.HandProgress == null) return;
            copy[Residence] = 0; copy[LastEnd] = 0;
            copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = copy.Card.HandProgress.Initial;
        }

        public static void EnrollHeldForm(IPlayable card, string enchantmentId)
        {
            if (!InHand(card)) return;
            card[HeldForm] = 1;
            card[PrivateAttachmentTarget] = card.Id;
            if (card.AppliedEnchantments?.Any(e => e.Card.Id == enchantmentId) == true) return;
            Generic.AddEnchantmentBlock(card.Game, Cards.FromId(enchantmentId), card, card);
        }

        public static IPlayable TransformHeld(IPlayable card, Card definition, Enchantment recurrence = null)
        {
            if (!InHand(card) || definition == null || recurrence != null &&
                (recurrence.Target != card || card.AppliedEnchantments?.Contains(recurrence) != true)) return null;
            using var entry = card.Controller.HandZone.DeferCardStateEntry();
            int generation = checked(card[Residence] + 1);
            card[HeldForm] = 1;
            card[PrivateAttachmentTarget] = card.Id;
            // A copied form can contribute another recurring ability; retain each subscribed identity.
            var retained = card.AppliedEnchantments?.Where(e => e.Power?.RetainInHeldForm == true).ToArray() ?? Array.Empty<Enchantment>();
            foreach (var actor in retained) card.AppliedEnchantments.Remove(actor);
            var result = Generic.ChangeEntity(card.Controller, card, definition, true, resetHeldState: true);
            foreach (var actor in retained)
            {
                if (result.AppliedEnchantments == null) result.AppliedEnchantments = new System.Collections.Generic.List<Enchantment>();
                result.AppliedEnchantments.Add(actor);
                actor.RebindCardStateTarget(result);
                // ChangeEntity reset the old modifiers; retained abilities still own their hand-state visuals.
                actor.Power?.Enchant?.ActivateTo(result, actor.ScriptTag1, actor.ScriptTag2);
            }
            result[GameTag.TAG_SCRIPT_DATA_NUM_1] = definition[GameTag.TAG_SCRIPT_DATA_NUM_1];
            result[GameTag.TAG_SCRIPT_DATA_NUM_2] = definition[GameTag.TAG_SCRIPT_DATA_NUM_2];
            result[Residence] = generation;
            CardStateBoundary.EnrollAttachments(result);
            result.Power?.HandEntryTask?.Process(result.Game, result.Controller, result, null);
            CostRules.RefreshHandAuras(card.Game);
            return result;
        }
    }
}
