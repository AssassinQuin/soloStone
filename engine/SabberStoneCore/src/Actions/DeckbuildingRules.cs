using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Submitted selections become controller payloads before any game action. The file owns the cards that change deck
    /// building (Hearthstone Wiki, E.T.C., Band Manager, Zilliax Deluxe 3000 and Prince Renathal): which cards carry a
    /// sideboard (<see cref="HasSideboard"/> and how many slots), the rules a deck and its sideboards must satisfy
    /// (<see cref="Validate"/>), the definition a starting deck card is created with (<see cref="StartingCard"/>), the
    /// band's pick (<see cref="TakeFromBand"/>) and the starting Health a deck dictates (<see cref="ApplyStartingHealth"/>).
    /// Prince Renathal (REV_018): "Your deck size and starting Health are 40." (Hearthstone Wiki, Prince Renathal.)
    /// Passive, no Battlecry: the player whose starting deck holds him begins the game with 40 Health,
    /// functioning similarly to a Start of Game effect; a Renathal that enters a game later changes nothing, and the
    /// 40-card deck size itself is not checked by the engine. "Azalina Soulsever and Prince Renathal cannot be put in
    /// same deck together" (same page) is a rule of <see cref="Validate"/>, and both stay out of an E.T.C. band
    /// (<see cref="ChangesDeckBuilding"/>).
    /// </summary>
    public static class DeckbuildingRules
    {
        public const string Beatrix = "JAIL_397", Underbelly = "JAIL_831";
        /// <summary>Azalina Soulsever, whose deck copies are prepared by CardSets/Client/Sets/AzalinaSoulsever.</summary>
        public const string Azalina = "JAIL_430";
        /// <summary>Prince Renathal: the player whose starting deck holds him begins with 40 Health. No Battlecry.</summary>
        public const string Renathal = "REV_018";
        /// <summary>The Core reserve reprint of Prince Renathal: the same card for the starting Health and for the Azalina rule.
        /// Hearthstone Wiki, Prince Renathal (Core): "Your deck size and starting Health are 40."</summary>
        public const string RenathalCore = "CORE_REV_018";
        private static bool IsRenathal(Card card) => card.Id == Renathal || card.Id == RenathalCore;
        /// <summary>E.T.C., Band Manager: a band of three cards, of which the Battlecry discovers one.</summary>
        public const string BandManager = "ETC_080";
        /// <summary>Zilliax Deluxe 3000: two modules make the card while the deck is built.</summary>
        public const string Zilliax = "TOY_330";
        /// <summary>
        /// Zilliax's eight modules, and the eight cosmetic pieces beside the collectible card itself.
        /// Hearthstone Wiki, Zilliax Deluxe 3000: "exactly two must be picked"; the art "is purely a cosmetic pick".
        /// </summary>
        // 两张纯数据表迁到 facts/league/catalogs/：
        // 维护只动 facts 文件；公开字段类型与内容不变，取用方零改动。
        public static readonly string[] ZilliaxModules = LoadCatalogArray("zilliax-modules");
        private static readonly HashSet<string> ZilliaxArt =
            new HashSet<string>(LoadCatalogArray("zilliax-art"), StringComparer.Ordinal);

        /// <summary>目录形状与 fabled-bundles.json 一致：单键对象（键是合体卡 TOY_330），数组序即原表序。</summary>
        private static string[] LoadCatalogArray(string name)
        {
            if (!Loader.Catalogs.TryGet(name, out var element))
                throw new InvalidOperationException("catalogs: " + name + " is missing from facts/league/catalogs/.");
            var ids = new List<string>();
            foreach (var row in element.EnumerateObject())
                foreach (var id in row.Value.EnumerateArray()) ids.Add(id.GetString());
            return ids.ToArray();
        }
        public static bool IsZilliaxModule(string id) => ZilliaxModules.Contains(id);
        /// <summary>One of Zilliax's eight cosmetic pieces (TOY_330t5 to TOY_330t12): a pick in the sideboard that never enters a game.</summary>
        public static bool IsZilliaxArt(string id) => ZilliaxArt.Contains(id);
        /// <summary>
        /// A card no random or discover pool deals: Zilliax (Hearthstone Wiki: Zilliax is in the card generation ban pool),
        /// every Titan (Hearthstone Wiki, Titan: "Titans can't be randomly summoned, transformed into, Discovered, or generated"),
        /// the two Starships (uncollectible launch results, see StarshipRules), and every card whose own file declares the
        /// retail per-card generation exclusion (<see cref="SabberStoneCore.Model.Card.ExcludedFromGeneration"/>: the client data carries it
        /// on tags 2936/4445 for the Start of Game / deck-building / Fabled cards, and the Hearthstone Wiki Generate page
        /// "Excluded from card generation" lists the rest by name — e.g. the Corpse-spending Death Knight cards and the
        /// Galactic Projection Orb).
        /// </summary>
        public static bool NeverGenerated(string id) => id == Zilliax || TitanRules.IsTitan(Cards.FromId(id)) || StarshipRules.IsShip(id)
            || (Cards.FromId(id)?.ExcludedFromGeneration ?? false);
        public static bool HasSideboard(string source) =>
            source == Beatrix || source == Underbelly || source == BandManager || source == Zilliax;
        /// <summary>
        /// A card the game keeps out of an E.T.C. band because it changes deck building itself: a sideboard card or
        /// Prince Renathal. The band manager is a sideboard card himself, so he stays out here as well.
        /// </summary>
        private static bool ChangesDeckBuilding(string id) => HasSideboard(id) || id == Renathal || id == RenathalCore;
        public static int SlotCount(string source) =>
            source == Beatrix ? 1 : source == Underbelly || source == BandManager || source == Zilliax ? 3 : 0;
        public static bool Eligible(string source, Card card, FormatType format)
        {
            if (card == null || !card.Collectible) return false;
            // 备牌和主牌在同一轮换窗口内，不能从注册入口推断赛制。
            if (format == FormatType.FT_CLASSIC || !Cards.IsFormatLegal(card, format)) return false;
            // The band follows the deck-building rules, so any collectible card but a hero and the cards that change
            // deck building themselves, which the game keeps out of it.
            if (source == BandManager) return card.Type != CardType.HERO
                && !card.Id.StartsWith("HERO", StringComparison.Ordinal) && !ChangesDeckBuilding(card.Id);
            if (!card.Implemented || card.Type != CardType.MINION) return false;
            if (source == Beatrix) return card.Cost == 2 && CardClassRules.IsAllowedInDeck(card, CardClass.PALADIN);
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return source == Underbelly && (card.Races.Contains(Race.BEAST) || card.Races.Contains(Race.ALL))
                && card.Class != CardClass.HUNTER && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                && card.MultiClassGroup == 0 && (mask == 0 || (mask & (mask - 1)) == 0);
        }
        /// <summary>正式牌表在创建实体之前校验。重演占位牌和机制测试不通过此入口。</summary>
        public static void ValidateConstructed(IReadOnlyList<Card> cards, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, CardClass heroClass)
        {
            foreach (Card card in cards)
                if (!Cards.IsFormatLegal(card, format) || !CardClassRules.IsAllowedInDeck(card, heroClass))
                    throw new InvalidOperationException($"Invalid {format} card for {heroClass}: {card?.Id ?? "unknown"}");
            int size = cards.Any(IsRenathal) ? 40 : 30;
            if (cards.Count != size) throw new InvalidOperationException($"Expected {size} main-deck cards, got {cards.Count}.");
            foreach (var group in cards.GroupBy(card => card.Identity))
                if (group.Count() > group.Min(card => card.MaxAllowedInDeck))
                    throw new InvalidOperationException($"Too many copies of {group.First().Id} across printings.");
            Validate(cards.Select(card => card.Id), sideboards, format, heroClass: heroClass);
        }

        public static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete = true, CardClass heroClass = CardClass.INVALID)
        {
            var ids = main.ToArray();
            if (format == FormatType.FT_CLASSIC)
            {
                if (ids.Length > 30 || (complete && ids.Length != 30))
                    throw new InvalidOperationException("Classic decks require 30 main-deck cards.");
                if (sideboards != null && sideboards.Count != 0)
                    throw new InvalidOperationException("Classic decks cannot have sideboards.");
                foreach (var copies in ids.GroupBy(id => id, StringComparer.Ordinal))
                {
                    if (copies.Key == null || !copies.Key.StartsWith("VAN_", StringComparison.Ordinal))
                        throw new InvalidOperationException("Invalid Classic card: " + copies.Key);
                    var card = Cards.FromId(copies.Key);
                    if (!Cards.IsFormatLegal(card, format) || copies.Count() > card.MaxAllowedInDeck)
                        throw new InvalidOperationException("Invalid Classic deck entry: " + copies.Key);
                }
                return;
            }
            // "Azalina Soulsever and Prince Renathal cannot be put in same deck together" (Hearthstone Wiki).
            if ((ids.Contains(Renathal) || ids.Contains(RenathalCore)) && ids.Contains(Azalina))
                throw new InvalidOperationException(
                    "Prince Renathal (REV_018) and Azalina Soulsever (JAIL_430) cannot be in the same deck.");
            foreach (var row in sideboards ?? new Dictionary<string, string[]>())
            {
                if (!HasSideboard(row.Key) || !ids.Contains(row.Key) || row.Value == null || row.Value.Length > SlotCount(row.Key))
                    throw new InvalidOperationException("Invalid deckbuilding sideboard.");
                if (row.Key == Zilliax)
                {
                    ValidateZilliax(row.Value, complete);
                    continue;
                }
                if (row.Value.Any(id => id == null || !Eligible(row.Key, Cards.FromId(id), format))
                    // The band follows the deck-building rules of the deck: its class's cards and neutrals.
                    || row.Key == BandManager && heroClass != CardClass.INVALID
                    && row.Value.Any(id => !CardClassRules.IsAllowedInDeck(Cards.FromId(id), heroClass)))
                    throw new InvalidOperationException("Invalid deckbuilding sideboard.");
                if (row.Value.GroupBy(id => id).Any(g => g.Count() > Limit(g.Key)
                    // "cannot exceed the 2-copy (1 for legendaries) rule when combined with the main deck" (Hearthstone Wiki).
                    || row.Key == BandManager && g.Count() + ids.Count(mainId => mainId == g.Key) > Limit(g.Key)))
                    throw new InvalidOperationException("Sideboard exceeds copy limit.");
                if (row.Key == Beatrix && row.Value.Any(ids.Contains))
                    throw new InvalidOperationException("Beatrix selection cannot also appear in the main deck.");
            }
            if (complete)
                foreach (string source in ids.Where(HasSideboard).Distinct())
                    if (sideboards == null || !sideboards.TryGetValue(source, out var slots) || !Complete(source, slots))
                        throw new InvalidOperationException("Missing sideboard selections for " + source);

            int Limit(string id) => Cards.FromId(id).Rarity == Rarity.LEGENDARY ? 1 : 2;
        }
        /// <summary>Exactly two different modules; one art piece may be present and none is needed.</summary>
        private static void ValidateZilliax(string[] slots, bool complete)
        {
            var modules = slots.Where(IsZilliaxModule).ToArray();
            if (slots.Any(id => !(IsZilliaxModule(id) || ZilliaxArt.Contains(id))) || slots.Count(ZilliaxArt.Contains) > 1
                || modules.Distinct().Count() != modules.Length || complete && modules.Length != 2)
                throw new InvalidOperationException("Invalid deckbuilding sideboard.");
        }
        private static bool Complete(string source, string[] slots) =>
            source == Zilliax ? slots.Count(IsZilliaxModule) == 2 : slots.Length == SlotCount(source);
        /// <summary>
        /// The definition a starting deck card is created with. A card assembled while the deck is built (Zilliax) is created
        /// as the sum of its two modules, the way the client creates it with the game; a selection that is not two modules is
        /// left as it is for <see cref="Validate"/> to report.
        /// </summary>
        internal static Card StartingCard(Card card, IReadOnlyDictionary<string, string[]> sideboards)
        {
            if (card.Id != Zilliax || sideboards == null || !sideboards.TryGetValue(Zilliax, out var slots)) return card;
            var modules = slots.Where(IsZilliaxModule).Distinct().Select(Cards.FromId).ToArray();
            return modules.Length == 2 ? GeneratedDefinitionRules.Deluxe(modules[0], modules[1]) : card;
        }
        internal static void Bind(Controller owner, IReadOnlyDictionary<string, string[]> sideboards, FormatType format)
        {
            Validate(owner.DeckCards.Select(c => c.Id), sideboards, format, heroClass: owner.BaseClass);
            if (format == FormatType.FT_CLASSIC &&
                (!Cards.HeroClasses.Contains(owner.BaseClass) ||
                 owner.DeckCards.Any(card => !CardClassRules.IsAllowedInDeck(card, owner.BaseClass))))
                throw new InvalidOperationException("Invalid class for Classic deck.");
            if (sideboards == null) return;
            foreach (var row in sideboards.OrderBy(row => row.Key, StringComparer.Ordinal))
                // Zilliax's modules are summed into the deck card; there is nothing left to look up during the game.
                foreach (string id in row.Value.Where(id => row.Key != Zilliax))
                    PayloadRules.StoreCard(owner, Cards.FromId(row.Key).AssetId, Cards.FromId(id), 0);
        }
        public static IPlayable[] Remaining(Controller owner, string source) => PayloadRules.Entries(owner, Cards.FromId(source).AssetId);
        internal static void Prepare(Game game)
        {
            foreach (var owner in new[] { game.Player1, game.Player2 })
            {
                var selected = Remaining(owner, Beatrix).SingleOrDefault();
                if (selected == null || selected[PayloadRules.Value] != 0) continue;
                selected[PayloadRules.Value] = 1;
                var creator = owner.DeckZone.First(p => p.Card.Id == Beatrix);
                for (int i = 0; i < 10; i++)
                    Entity.FromCard(owner, selected.Card, new EntityData {
                        [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id
                    }, owner.DeckZone);
            }
        }

        /// <summary>
        /// "If your deck started with no duplicates" (Reno, Lone Ranger; Deepminer Brann, Gunslinger Kurtrus, Rheastrasza and
        /// Spirit of the Badlands say the same; the wiki files it under Highlander): no two cards of the controller's starting
        /// deck share a card identity. The starting deck is <see cref="Controller.DeckCards"/>; what left it since does not count.
        /// The live-deck gauge at the moment of play is <see cref="HasNoDuplicates"/>.
        /// </summary>
        public static bool StartedWithNoDuplicates(Controller controller) =>
            !controller.DeckCards.GroupBy(card => card.Identity).Any(group => group.Skip(1).Any());

        /// <summary>
        /// 「牌库里没有相同的牌」的活牌库口径：按此刻 <see cref="Controller.DeckZone"/> 里的实体判，战吼结算那一刻
        /// 之后被洗进来的、抽走的都会改变答案。两个口径的分工——卡面写「如果你的套牌里没有相同的牌」而规则读
        /// 「开局」的（孤胆游侠雷诺 WW_0700、深矿布莱恩 DEEP_020 那批）走 <see cref="StartedWithNoDuplicates"/>；规则读
        /// 「打出去那一刻」的走本方法（Highlander 页 Notes：「Highlander Battlecries check for your current deck
        /// state when played.」：启迪者伊莉斯经引擎的 SelfCondition.IsNoDupeInDeck，迷失者塞尔杜林 WW_815 经本方法）。
        /// 判重的键都是卡牌身份（<see cref="Card.Identity"/>，同一张卡的重印算同一张：寒冰屏障的经典版 EX1_289
        /// 和核心版 CORE_EX1_289 同在牌库就算有重复；CardIdentity #225 的口径），不是卡牌 Id。
        /// </summary>
        public static bool HasNoDuplicates(Controller controller) =>
            !controller.DeckZone.GroupBy(p => p.Card.Identity).Any(group => group.Skip(1).Any());

        /// <summary>
        /// 牌库（可过滤）按卡牌身份（<see cref="Card.Identity"/>）分组：每组是此刻牌库里同一张卡（重印也算同一张）
        /// 的实体列表，保持牌库次序。是 <see cref="HasNoDuplicates"/> 那个口径的取样形态：「从你的牌库中发现一张
        /// 不同的牌」一类的选项按身份取（同名的两张算一个选项），组内取哪一个、取几组由调用处决定
        /// （DiscoverRealRules.Take 均匀抽几组、组内随机挑一张；观赏鸟类、挑选配种者取组内第一个），本方法只负责分组。
        /// </summary>
        public static List<List<IPlayable>> DistinctByIdentity(Controller controller, Func<IPlayable, bool> filter = null)
        {
            IEnumerable<IPlayable> deck = controller.DeckZone;
            if (filter != null) deck = deck.Where(filter);
            return deck.GroupBy(p => p.Card.Identity).Select(group => group.ToList()).ToList();
        }

        /// <summary>
        /// Prince Renathal's Health: the player whose starting deck holds him begins the game with 40 Health instead of
        /// the hero card's own, the same assignment Azalina's deck copy makes. A Renathal that enters the game later
        /// changes nothing; the 40 cards themselves are not checked. Called once at game start, after the decks are
        /// built and before the first turn.
        /// </summary>
        internal static void ApplyStartingHealth(Game game)
        {
            foreach (var owner in new[] { game.Player1, game.Player2 })
                if (owner.DeckCards.Any(IsRenathal))
                    owner.Hero.BaseHealth = 40;
        }
        public static void Receive(Controller owner, IPlayable offer)
        {
            if (offer == null) return;
            var slot = Remaining(owner, Underbelly).FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (slot == null) return;
            PayloadRules.Remove(slot);
            // A fresh result retains its additive discount through normal hand-entry and overflow policy.
            var result = Entity.FromCard(owner, offer.Card, new EntityData { [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = offer[GameTag.CREATOR], [GameTag.DISPLAYED_CREATOR] = offer[GameTag.DISPLAYED_CREATOR] });
            SabberStoneCore.Enchants.Effects.ReduceCost(3).ApplyTo(result);
            result[GameTag.ZONE] = (int)Zone.HAND;
            if (!DrawReplacementRules.RetainOverdraw(owner, result)) Generic.AddHandPhase(owner, result);
        }
        /// <summary>
        /// The band manager's pick: one copy leaves the band for the rest of the game and a fresh one enters the hand
        /// (Hearthstone Wiki, E.T.C., Band Manager). The band is the player's, so any Battlecry of theirs draws on it.
        /// </summary>
        internal static void TakeFromBand(Controller owner, IPlayable offer)
        {
            if (offer == null) return;
            var slot = Remaining(owner, BandManager).FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (slot == null) return;
            PayloadRules.Remove(slot);
            Generic.AddHand(owner, Entity.FromCard(owner, offer.Card));
        }
    }
}
