using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace SabberStoneCore.Actions
{
	/// <summary>一张生成实体的来路种类（搜索抽世界的设计 2026-12-18 §4）。开局的牌没有来路：Opening 是默认值，
	/// 开局建牌库的两处不布点。其余每一张实体在生成时都带来路，跟着实体走、克隆带得走。</summary>
	public enum ProvenanceKind : byte { Opening = 0, Fixed = 1, Discover = 2, RandomCard = 3, FromHand = 4, FromDeck = 5, Summon = 6, Transform = 7 }

	/// <summary>一张生成实体的来路：记的是建池的条件（数据，不存委托）。世界里这张牌从它来路的真实池里重抽。</summary>
	public readonly struct Provenance
	{
		public Provenance(ProvenanceKind kind, int p1 = 0, int p2 = 0, int p3 = 0)
		{
			Kind = kind;
			P1 = p1;
			P2 = p2;
			P3 = p3;
		}

		public ProvenanceKind Kind { get; }

		/// <summary>Fixed/Discover/RandomCard：来源卡的 AssetId；FromHand/FromDeck：0。</summary>
		public int P1 { get; }

		/// <summary>RandomCard：过滤器（类型和职业位）；其余 0。</summary>
		public int P2 { get; }

		/// <summary>备用。</summary>
		public int P3 { get; }

		public bool IsOpening => Kind == ProvenanceKind.Opening;
	}

	/// <summary>一个抽好的世界。只说每个槽是哪张牌，不表达状态（spec §5，负责人 2026-12-18 确认）：
	/// 减费、亮牌这些是引擎的功能，世界里没有它们的位置；采样器不读、不搬，Install 只收每槽一张卡牌。
	/// 数组按对方暗区实体的区里次序排；null 槽不换（身份标记在的、位置标记在的、残差的槽都留真牌）。</summary>
	public sealed class WorldSample
	{
		/// <summary>对方手牌，按实体在区里的次序；null = 这个槽不换。</summary>
		public Card[] HandSlots;

		/// <summary>对方牌库，按实体次序；null = 不换。</summary>
		public Card[] DeckSlots;

		/// <summary>对方奥秘区的普通奥秘（不含任务和职业牌），按实体次序；null = 不换。</summary>
		public Card[] SecretSlots;

		/// <summary>换完后的牌库次序（实体下标的排列：order[i] = 现在排在 i 的实体装完之后坐的下标）；null = 不重排。</summary>
		public int[] DeckOrder;

		/// <summary>奥秘区的同一种重排；null = 不重排。</summary>
		public int[] SecretOrder;

		/// <summary>换完后的手牌次序（同一约定：order[i] = 现在排在 i 的实体装完之后坐的下标）；null = 不重排。
		/// 手牌次序是对方不知道的（被偷的牌在哪一张只有持有者知道），重排把它抹掉；位置标记在的手牌不动。</summary>
		public int[] HandOrder;

		public int ArchetypeIndex, VersionIndex;

		/// <summary>采样器的读数（装填不动它们）：重抽的槽、按来路重抽的实体、残差槽、池发不满留下的槽。</summary>
		public int Redrawn, ProvenanceRedrawn, Residual, KeepShort;

		/// <summary>残差槽的实体号（真牌不在候选牌表并集里、留下的槽）。</summary>
		public IReadOnlyList<int> ResidualEntityIds;
	}

	/// <summary>引擎的隐藏区机制（搜索抽世界，value-network V2 第 5 步，设计 2026-12-18 §3/§5/§7）。
	/// 模拟器只走这里，不碰区域内部。两种持久标记和来路都存 Game 级的 HiddenInfo（键是实体号，
	/// 拷贝构造整表带走），不放 tag：GameTag.REVEALED 是协议显示标记（亮出即收回），历史里的 ShowEntity
	/// 是全知的，都不能当「对方知道」。三条设标记规则（哪些效果属于哪条，布点在生成和移动的路径上）：
	/// 1 从对方看得见的区域进入暗区（场上、武器、墓地，或对方自己的手牌——被偷的人看得见是哪张走了）；
	/// 2 由公开的效果定死生成的牌（对方塞进我暗区的写死牌、后手的硬币）；
	/// 3 被效果亮给两边看的牌，亮的时候带着位置的，位置标记一起设。</summary>
	public static class HiddenZoneRules
	{
		/// <summary>Install 的换装期间置位：OnTransformed 看到它就跳过——世界装填不换来路、不重判标记。
		/// 读点还有 Generic.ChangeEntity 的手牌进手钩子（Roll/Split/进度会改定义与槽账，装填期间不跑）。</summary>
		private static bool _installing;

		/// <summary>Install 的换装是否正在进行：机制侧的进手钩子看到它就退。</summary>
		internal static bool Installing => _installing;

		/// <summary>对方知道这张是哪张了（持久标记，跟着实体走到它被变形为止）。</summary>
		public static void SetKnownToOpponent(IPlayable card, bool value = true)
		{
			if (card?.Game == null) return;
			card.Game.HiddenInfo.SetKnownToOpponent(card.Id, value);
		}

		public static bool KnownToOpponent(IPlayable card)
			=> card?.Game != null && card.Game.HiddenInfo.KnownToOpponent(card.Id);

		/// <summary>对方知道这张在第几张了（持久标记；换了区域或位置、牌库洗过就清掉）。</summary>
		public static void SetPositionKnownToOpponent(IPlayable card, bool value = true)
		{
			if (card?.Game == null) return;
			card.Game.HiddenInfo.SetPositionKnownToOpponent(card.Id, value);
		}

		public static bool PositionKnownToOpponent(IPlayable card)
			=> card?.Game != null && card.Game.HiddenInfo.PositionKnownToOpponent(card.Id);

		public static void ClearPositionKnown(IPlayable card) => SetPositionKnownToOpponent(card, false);

		public static void SetProvenance(IPlayable card, in Provenance provenance)
		{
			if (card?.Game == null) return;
			card.Game.HiddenInfo.SetProvenance(card.Id, provenance);
		}

		/// <summary>这张实体生成时记下的来路；开局的牌没有（Opening）。</summary>
		public static Provenance ProvenanceOf(IPlayable card)
			=> card?.Game == null ? default : card.Game.HiddenInfo.ProvenanceOf(card.Id);

		/// <summary>
		/// 暗区槽换得动定义的卡牌类型（<see cref="Install"/> 的排除清单，唯一来源）。英雄牌、附魔、技能这些
		/// ChangeEntity 换不了定义，也不该被发进槽。读点共三处，都走这里、不要抄第二份：
		/// <see cref="CheckSlotType"/>（槽上装的每张牌）、模拟器 WorldSampler 的池过滤（牌表池和来路真实池）、
		/// 以及 WorldSampler 的 Classify（换不动定义的实体判残差、留真牌，别把槽顶成作废的世界）。
		/// </summary>
		public static bool DefinitionSwappable(Card card) => card != null && (
			card.Type == CardType.MINION || card.Type == CardType.SPELL
			|| card.Type == CardType.WEAPON || card.Type == CardType.LOCATION);

		/// <summary>
		/// Install 的奥秘槽账：普通奥秘数组，按 <c>secret[i]</c> 的次序。SecretZone 的枚举器在普通奥秘之外
		/// 还给出任务、任务线和图腾/讯令（公开牌，SecretZoneEnumerator），那些不在装填的槽账里——Install 只核
		/// <c>secret.Count</c>、只换 <c>secret[i]</c>，SecretZone.ChangeEntity 也只支持普通槽。模拟器的
		/// WorldSampler 从这里取奥秘槽，和装填端同一份账，任务在场时两边才对得上；任务这些牌天生不进槽，
		/// 世界不表达它们，Install 也不碰它们。
		/// </summary>
		public static IReadOnlyList<Spell> InstallableSecretSlots(SecretZone zone)
		{
			var slots = new List<Spell>(zone.Count);
			for (int i = 0; i < zone.Count; i++) slots.Add(zone[i]);
			return slots;
		}

		/// <summary>Generic.ChangeEntity 在定义换掉之后调（布在 ChangeEntity 的那一处回调）。
		/// 来路按新定义换成 Fixed（变形写死的；随机变形的布点随后换成对应的池），身份和位置标记按 R1 重判：
		/// 变形后是哪张由来路重新定，所以先清掉，效果自己重新设。Install 自己的换装先置 _installing，
		/// 这里跳过——世界装填不换来路，也不动标记。</summary>
		public static void OnTransformed(IPlayable card)
		{
			if (_installing || card?.Game == null) return;
			Model.HiddenInfo info = card.Game.HiddenInfo;
			info.SetKnownToOpponent(card.Id, false);
			info.SetPositionKnownToOpponent(card.Id, false);
			info.SetProvenance(card.Id, new Provenance(ProvenanceKind.Fixed, card.Card.AssetId));
		}

		/// <summary>模拟器的唯一入口：把一个抽好的世界装进副本（spec §7）。
		/// 原地换：每个被重抽的实体走引擎的变形路径换定义，实体号、控制者、区域都不变，手牌的位置不变；
		/// 手牌保留附着（费用修饰留在真实的槽位上），牌库和奥秘的位置要随机排，那两个区换牌不带槽位状态；
		/// 然后按 DeckOrder/SecretOrder 静默重排（不发事件、不重开触发器、不改 OrderOfPlay）；
		/// 最后核对，不过就抛 InvalidOperationException（Search 作废这一次模拟并计数）。
		/// 观察编码由 Search 核（这里不引模拟器）。副本没有历史，换牌不发事件。</summary>
		public static void Install(Game worldClone, Controller them, in WorldSample sample)
		{
			if (worldClone == null)
				throw new InvalidOperationException("Install: the world clone is missing.");
			if (them == null || them.Game != worldClone)
				throw new InvalidOperationException("Install: them is not a controller of the world clone.");
			if (sample == null)
				throw new InvalidOperationException("Install: the world sample is missing.");

			HandZone hand = them.HandZone;
			DeckZone deck = them.DeckZone;
			SecretZone secret = them.SecretZone;
			Controller root = them.Opponent;
			int handCount = hand.Count, deckCount = deck.Count, secretCount = secret.Count;

			if (sample.HandSlots != null && sample.HandSlots.Length != handCount)
				throw new InvalidOperationException(
					$"Install: HandSlots holds {sample.HandSlots.Length} slots against {handCount} hand cards.");
			if (sample.DeckSlots != null && sample.DeckSlots.Length != deckCount)
				throw new InvalidOperationException(
					$"Install: DeckSlots holds {sample.DeckSlots.Length} slots against {deckCount} deck cards.");
			if (sample.SecretSlots != null && sample.SecretSlots.Length != secretCount)
				throw new InvalidOperationException(
					$"Install: SecretSlots holds {sample.SecretSlots.Length} slots against {secretCount} secrets.");

			ValidateOrder(sample.DeckOrder, deckCount, "DeckOrder");
			ValidateOrder(sample.SecretOrder, secretCount, "SecretOrder");
			ValidateOrder(sample.HandOrder, handCount, "HandOrder");
			CheckPositionMarkedStay(sample.DeckOrder, deck, "deck");
			CheckPositionMarkedStay(sample.SecretOrder, secret, "secret");
			CheckPositionMarkedStay(sample.HandOrder, hand, "hand");

			// 槽的合法性：身份标记在的、位置标记在的和残差槽都留着真牌（槽必须是 null）；
			// 残差实体必须真的在他们的暗区里。身份标记在的牌被重排走到哪个槽都行，但不许换定义。
			HashSet<int> residual = sample.ResidualEntityIds == null ? null : new HashSet<int>(sample.ResidualEntityIds);
			ValidateKept(sample.HandSlots, hand, "hand", residual);
			ValidateKept(sample.DeckSlots, deck, "deck", residual);
			ValidateKept(sample.SecretSlots, secret, "secret", residual);
			if (residual != null && residual.Count != 0)
			{
				// 残差槽的正确形态是 null（不换），所以上面的核对只在错误路径碰到残差实体；
				// 这里核对的剩下一条：每个残差实体确实在他们的暗区里。
				var hiddenIds = new HashSet<int>();
				foreach (IPlayable e in hand) hiddenIds.Add(e.Id);
				foreach (IPlayable e in deck) hiddenIds.Add(e.Id);
				foreach (IPlayable e in secret) hiddenIds.Add(e.Id);
				foreach (int id in residual)
					if (!hiddenIds.Contains(id))
						throw new InvalidOperationException($"Install: residual entity {id} is not in their hidden zones.");
			}

			// 奥秘槽换上的牌必须同类型：SecretZone.ChangeEntity 只支持同类型，跨类型会留下旧实体，
			// 区域和登记表脱节。手牌和牌库只装打得出的牌（变形路径不收英雄牌和附魔）。
			for (int i = 0; i < secretCount; i++)
				if (sample.SecretSlots != null && sample.SecretSlots[i] != null
					&& sample.SecretSlots[i].Type != secret[i].Card.Type)
					throw new InvalidOperationException(
						$"Install: secret slot {i} would change the type ({secret[i].Card.Type} into {sample.SecretSlots[i].Type}).");
			CheckSlotType(sample.HandSlots, "hand");
			CheckSlotType(sample.DeckSlots, "deck");

			// 装之前的基准：张数、实体号、手牌位置、暗区的标记、根方三个区、重排区的 OrderOfPlay。
			List<int> handBefore = Ids(hand);
			List<int> deckBefore = Ids(deck);
			List<int> secretBefore = Ids(secret);
			List<(int Id, int Position)> handPositionsBefore = HandPositions(hand);
			Dictionary<int, (bool Known, bool PositionKnown, int Slot)> marksBefore = MarkSnapshot(them);
			List<(int Id, int Asset)> rootHandBefore = ZoneSnapshot(root.HandZone);
			List<(int Id, int Asset)> rootDeckBefore = ZoneSnapshot(root.DeckZone);
			List<(int Id, int Asset)> rootSecretBefore = ZoneSnapshot(root.SecretZone);
			List<(int Id, int Oop)> oopBefore = OrderOfPlaySnapshot(deck, secret);

			// 换定义：手牌保留附着（removeEnchantments: false），牌库和奥秘丢（true），intercept: false
			// （世界装填不走变形拦截）。先奥秘、手牌，再牌库（spec §6 的发牌次序），然后静默重排。
			// 换之前置 _installing：ChangeEntity 的 OnTransformed 回调跳过，来路和标记留在真槽的记录上。
			_installing = true;
			try
			{
				if (sample.SecretSlots != null)
					for (int i = 0; i < secretCount; i++)
						if (sample.SecretSlots[i] != null)
						{
							int secretOop = secret[i].OrderOfPlay;
							Generic.ChangeEntity(them, secret[i], sample.SecretSlots[i],
								removeEnchantments: true, intercept: false);
							// 秘密的触发在施法时挂（CastSpell 的 Activate(spell)）；ChangeEntity 清了旧触发，
							// 秘密区没有重挂的分支——世界里换出来的秘密要能触发，装完按同一条路重挂。
							// Activate 会分配新的 OrderOfPlay；换出来的秘密继承原来那张的触发次序（这是
							// 「换一张牌」不是「新加一张牌」），装完把旧的还给它。
							secret[i].Power?.Trigger?.Activate(secret[i]);
							secret[i].OrderOfPlay = secretOop;
						}
				if (sample.HandSlots != null)
					for (int i = 0; i < handCount; i++)
						if (sample.HandSlots[i] != null)
							Generic.ChangeEntity(them, hand[i], sample.HandSlots[i],
								removeEnchantments: false, intercept: false);
				if (sample.DeckSlots != null)
					for (int i = 0; i < deckCount; i++)
						if (sample.DeckSlots[i] != null)
							Generic.ChangeEntity(them, deck[i], sample.DeckSlots[i],
								removeEnchantments: true, intercept: false);
				// 换装核对必须在重排【前】：槽位下标 = 实体下标（见 VerifyRelabelled 的注释）。
				VerifyRelabelled(sample.HandSlots, hand, "hand");
				VerifyRelabelled(sample.DeckSlots, deck, "deck");
				VerifyRelabelled(sample.SecretSlots, secret, "secret");
				if (sample.SecretOrder != null) secret.ReorderSilently(sample.SecretOrder);
				if (sample.DeckOrder != null) deck.ReorderSilently(sample.DeckOrder);
				if (sample.HandOrder != null) hand.ReorderSilently(sample.HandOrder);
			}
			finally
			{
				_installing = false;
			}

			// 核对（引擎侧的：张数、实体号、手牌位置、标记的牌、根方三区、OrderOfPlay）。错一处就抛。
			if (hand.Count != handCount || deck.Count != deckCount || secret.Count != secretCount)
				throw new InvalidOperationException(
					$"Install: the hidden zone counts changed ({hand.Count}/{deck.Count}/{secret.Count}"
					+ $" against {handCount}/{deckCount}/{secretCount}).");
			if (!SameMembers(Ids(hand), handBefore))
				throw new InvalidOperationException("Install: the hand lost or gained an entity.");
			if (sample.HandOrder == null && !HandPositions(hand).SequenceEqual(handPositionsBefore))
				throw new InvalidOperationException("Install: the hand moved without an order (hand positions must not change).");
			if (sample.HandOrder != null)
				for (int i = 0; i < handCount; i++)
					if (hand[i].ZonePosition != i)
						throw new InvalidOperationException(
							$"Install: the hand reorder left entity {hand[i].Id} at position {hand[i].ZonePosition} against index {i}.");
			if (!SameMembers(Ids(deck), deckBefore))
				throw new InvalidOperationException("Install: the deck lost or gained an entity.");
			if (!SameMembers(Ids(secret), secretBefore))
				throw new InvalidOperationException("Install: the secret zone lost or gained an entity.");
			VerifyMarks(them, marksBefore);
			VerifyOrderOfPlay(deck, secret, oopBefore);
			VerifyRoot(root, rootHandBefore, rootDeckBefore, rootSecretBefore);
		}

		private static void ValidateOrder(int[] order, int count, string name)
		{
			if (order == null) return;
			if (order.Length != count)
				throw new InvalidOperationException(
					$"Install: {name} holds {order.Length} entries against {count} entities.");
			var seen = new bool[count];
			for (int i = 0; i < order.Length; i++)
			{
				int index = order[i];
				if (index < 0 || index >= count || seen[index])
					throw new InvalidOperationException(
						$"Install: {name} is not a permutation (entry {i} points at {index}).");
				seen[index] = true;
			}
		}

		private static void CheckPositionMarkedStay(int[] order, DeckZone deck, string name)
		{
			if (order == null) return;
			for (int i = 0; i < deck.Count; i++)
				if (PositionKnownToOpponent(deck[i]) && order[i] != i)
					throw new InvalidOperationException(
						$"Install: the {name} reorder moves the position-marked entity {deck[i].Id} from index {i}.");
		}

		private static void CheckPositionMarkedStay(int[] order, HandZone hand, string name)
		{
			if (order == null) return;
			for (int i = 0; i < hand.Count; i++)
				if (PositionKnownToOpponent(hand[i]) && order[i] != i)
					throw new InvalidOperationException(
						$"Install: the {name} reorder moves the position-marked entity {hand[i].Id} from index {i}.");
		}

		private static void CheckPositionMarkedStay(int[] order, SecretZone secret, string name)
		{
			if (order == null) return;
			for (int i = 0; i < secret.Count; i++)
				if (PositionKnownToOpponent(secret[i]) && order[i] != i)
					throw new InvalidOperationException(
						$"Install: the {name} reorder moves the position-marked entity {secret[i].Id} from index {i}.");
		}

		private static void ValidateKept(Card[] slots, HandZone hand, string name, HashSet<int> residual)
		{
			if (slots == null) return;
			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] == null) continue;
				IPlayable entity = hand[i];
				CheckKeptSlot(entity, name, i, residual);
			}
		}

		private static void ValidateKept(Card[] slots, DeckZone deck, string name, HashSet<int> residual)
		{
			if (slots == null) return;
			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] == null) continue;
				IPlayable entity = deck[i];
				CheckKeptSlot(entity, name, i, residual);
			}
		}

		private static void ValidateKept(Card[] slots, SecretZone secret, string name, HashSet<int> residual)
		{
			if (slots == null) return;
			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] == null) continue;
				IPlayable entity = secret[i];
				CheckKeptSlot(entity, name, i, residual);
			}
		}

		private static void CheckKeptSlot(IPlayable entity, string name, int slot, HashSet<int> residual)
		{
			if (KnownToOpponent(entity))
				throw new InvalidOperationException(
					$"Install: {name} slot {slot} is redrawn but identity-marked ({entity.Card.Id} must keep its card).");
			if (PositionKnownToOpponent(entity))
				throw new InvalidOperationException(
					$"Install: {name} slot {slot} is redrawn but position-marked ({entity.Card.Id} stays put).");
			if (residual != null && residual.Contains(entity.Id))
				throw new InvalidOperationException(
					$"Install: {name} slot {slot} is redrawn but entity {entity.Id} is residual (residual slots keep the true card).");
		}

		private static void CheckSlotType(Card[] slots, string name)
		{
			if (slots == null) return;
			for (int i = 0; i < slots.Length; i++)
			{
				Card card = slots[i];
				if (card == null || DefinitionSwappable(card)) continue;
				throw new InvalidOperationException(
					$"Install: {name} slot {i} holds a {card.Type} card ({card.Id}); the world deals playable cards only.");
			}
		}

		private static List<int> Ids<T>(Zone<T> zone) where T : IPlayable
		{
			var ids = new List<int>(zone.Count);
			for (int i = 0; i < zone.Count; i++)
				ids.Add(zone[i].Id);
			return ids;
		}

		private static List<(int Id, int Position)> HandPositions(HandZone hand)
		{
			var positions = new List<(int Id, int Position)>(hand.Count);
			for (int i = 0; i < hand.Count; i++)
				positions.Add((hand[i].Id, hand[i].ZonePosition));
			return positions;
		}

		private static List<(int Id, int Asset)> ZoneSnapshot<T>(Zone<T> zone) where T : IPlayable
		{
			var snapshot = new List<(int Id, int Asset)>(zone.Count);
			for (int i = 0; i < zone.Count; i++)
				snapshot.Add((zone[i].Id, zone[i].Card.AssetId));
			return snapshot;
		}

		/// <summary>他们暗区里每一张的标记和所在槽（手牌是 ZonePosition，牌库和奥秘是区里的下标）。</summary>
		private static Dictionary<int, (bool Known, bool PositionKnown, int Slot)> MarkSnapshot(Controller them)
		{
			var marks = new Dictionary<int, (bool, bool, int)>();
			foreach (IPlayable entity in Enumerate(them.HandZone, them.DeckZone, them.SecretZone))
				marks.Add(entity.Id,
					(KnownToOpponent(entity), PositionKnownToOpponent(entity), SlotOf(them, entity)));
			return marks;
		}

		private static IEnumerable<IPlayable> Enumerate(HandZone hand, DeckZone deck, SecretZone secret)
		{
			for (int i = 0; i < hand.Count; i++) yield return hand[i];
			for (int i = 0; i < deck.Count; i++) yield return deck[i];
			for (int i = 0; i < secret.Count; i++) yield return secret[i];
		}

		private static int SlotOf(Controller them, IPlayable entity)
		{
			if (entity.Zone == them.HandZone) return entity.ZonePosition;
			if (entity.Zone == them.DeckZone) return IndexOf(them.DeckZone, entity);
			if (entity.Zone == them.SecretZone) return IndexOf(them.SecretZone, entity);
			return -1;
		}

		private static int IndexOf<T>(Zone<T> zone, IPlayable entity) where T : IPlayable
		{
			for (int i = 0; i < zone.Count; i++)
				if (zone[i].Id == entity.Id)
					return i;
			return -1;
		}

		private static void VerifyMarks(Controller them,
			Dictionary<int, (bool Known, bool PositionKnown, int Slot)> marksBefore)
		{
			foreach (var pair in marksBefore)
			{
				(IPlayable entity, int slot) = Locate(them, pair.Key);
				if (entity == null)
					throw new InvalidOperationException(
						$"Install: the marked entity {pair.Key} left their hidden zones.");
				if (KnownToOpponent(entity) != pair.Value.Known
					|| PositionKnownToOpponent(entity) != pair.Value.PositionKnown)
					throw new InvalidOperationException(
						$"Install: the marks of entity {pair.Key} changed during the install "
						+ $"(was known {pair.Value.Known}/positioned {pair.Value.PositionKnown}).");
				if (pair.Value.PositionKnown && slot != pair.Value.Slot)
					throw new InvalidOperationException(
						$"Install: the position-marked entity {pair.Key} moved from slot {pair.Value.Slot} to {slot}.");
			}
		}

		/// <summary>按实体号在他们的三个暗区里找（手牌、牌库、奥秘各按自己的下标）；不在就返回 null。</summary>
		private static (IPlayable Entity, int Slot) Locate(Controller them, int id)
		{
			for (int i = 0; i < them.HandZone.Count; i++)
				if (them.HandZone[i].Id == id) return (them.HandZone[i], them.HandZone[i].ZonePosition);
			for (int i = 0; i < them.DeckZone.Count; i++)
				if (them.DeckZone[i].Id == id) return (them.DeckZone[i], i);
			for (int i = 0; i < them.SecretZone.Count; i++)
				if (them.SecretZone[i].Id == id) return (them.SecretZone[i], i);
			return (null, -1);
		}

		private static void VerifyRelabelled<T>(Card[] slots, Zone<T> zone, string name) where T : IPlayable
		{
			// 只在静默重排【之前】调用：此时槽位下标 = 实体在区里的下标，一一直 correspond。
			// 重排之后实体换了位置，而没换装的槽（null）的真实牌不在样本里，post-hoc 对不上——
			// 重排的正确性由 ValidateOrder 的排列校验和实体号核对保证。
			if (slots == null) return;
			for (int i = 0; i < slots.Length; i++)
			{
				Card wanted = slots[i];
				if (wanted == null) continue;
				if (zone[i].Card.AssetId != wanted.AssetId)
					throw new InvalidOperationException(
						$"Install: {name} slot {i} holds {zone[i].Card.Id} against the sampled {wanted.Id}.");
			}
		}

		private static List<(int Id, int Oop)> OrderOfPlaySnapshot(DeckZone deck, SecretZone secret)
		{
			var oop = new List<(int Id, int Oop)>(deck.Count + secret.Count);
			for (int i = 0; i < deck.Count; i++)
				oop.Add((deck[i].Id, deck[i].OrderOfPlay));
			for (int i = 0; i < secret.Count; i++)
				oop.Add((secret[i].Id, secret[i].OrderOfPlay));
			return oop;
		}

		private static void VerifyOrderOfPlay(DeckZone deck, SecretZone secret, List<(int Id, int Oop)> before)
		{
			// 不变量是「每个实体的 OrderOfPlay 没变」，不是「区里次序没变」——静默重排本来就调换站位
			// （设计第 3 节），按实体号排一遍再比，次序的差异不算错。
			List<(int Id, int Oop)> now = OrderOfPlaySnapshot(deck, secret);
			var beforeById = before.OrderBy(pair => pair.Id).ToList();
			var nowById = now.OrderBy(pair => pair.Id).ToList();
			if (!nowById.SequenceEqual(beforeById))
				throw new InvalidOperationException("Install: a hidden-zone reorder changed an OrderOfPlay.");
		}

		private static void VerifyRoot(Controller root,
			List<(int Id, int Asset)> handBefore, List<(int Id, int Asset)> deckBefore,
			List<(int Id, int Asset)> secretBefore)
		{
			if (!ZoneSnapshot(root.HandZone).SequenceEqual(handBefore)
				|| !ZoneSnapshot(root.DeckZone).SequenceEqual(deckBefore)
				|| !ZoneSnapshot(root.SecretZone).SequenceEqual(secretBefore))
				throw new InvalidOperationException(
					"Install: the root player's hand, deck or secrets changed (only their opponent's hidden zones are relabelled).");
		}

		private static bool SameMembers(List<int> now, List<int> before)
		{
			if (now.Count != before.Count) return false;
			var set = new HashSet<int>(before);
			foreach (int id in now)
				if (!set.Remove(id))
					return false;
			return set.Count == 0;
		}
	}
}

namespace SabberStoneCore.Model
{
	/// <summary>暗区的持久状态：身份标记、位置标记和来路，键是实体号。存 Game 级不进 tag：
	/// GameTag.REVEALED 是协议上的显示标记，亮出即收回；历史里的 ShowEntity 是全知的，对方私下抽牌也写。
	/// 拷贝构造整表带走（CloneForSimulation 之后两种标记和来路都在——克隆的实体号不变）。</summary>
	internal sealed class HiddenInfo
	{
		private readonly struct Entry
		{
			public Entry(bool known, bool positionKnown, SabberStoneCore.Actions.Provenance provenance)
			{
				Known = known;
				PositionKnown = positionKnown;
				Provenance = provenance;
			}

			public bool Known { get; }
			public bool PositionKnown { get; }
			public SabberStoneCore.Actions.Provenance Provenance { get; }
		}

		private Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

		internal bool KnownToOpponent(int entityId)
			=> _entries.TryGetValue(entityId, out Entry entry) && entry.Known;

		internal bool PositionKnownToOpponent(int entityId)
			=> _entries.TryGetValue(entityId, out Entry entry) && entry.PositionKnown;

		internal SabberStoneCore.Actions.Provenance ProvenanceOf(int entityId)
			=> _entries.TryGetValue(entityId, out Entry entry) ? entry.Provenance : default;

		internal void SetKnownToOpponent(int entityId, bool value)
		{
			_entries.TryGetValue(entityId, out Entry entry);
			_entries[entityId] = new Entry(value, entry.PositionKnown, entry.Provenance);
		}

		internal void SetPositionKnownToOpponent(int entityId, bool value)
		{
			_entries.TryGetValue(entityId, out Entry entry);
			_entries[entityId] = new Entry(entry.Known, value, entry.Provenance);
		}

		internal void SetProvenance(int entityId, in SabberStoneCore.Actions.Provenance provenance)
		{
			_entries.TryGetValue(entityId, out Entry entry);
			_entries[entityId] = new Entry(entry.Known, entry.PositionKnown, provenance);
		}

		internal HiddenInfo Clone()
		{
			var copy = new HiddenInfo();
			copy._entries = new Dictionary<int, Entry>(_entries);
			return copy;
		}
	}
}
