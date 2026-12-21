using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Loader
{
    public sealed class InstalledClassicDefinitions
    {
        // The launch collectibles in the bundled Core, Expert and Hall of Fame definitions end at DBF 1754.
        // This stable ledger allows an old save to be validated even on a fresh install without Classic assets.
        public static IEnumerable<Card> CollectionLedger() => Cards.All.Where(c => c.Collectible && c.AssetId > 0 &&
            c.AssetId <= 1754 && c.Type != CardType.HERO && (c.Set == CardSet.CORE || c.Set == CardSet.EXPERT1 || c.Set == CardSet.HOF))
            .Select(c => new Card("VAN_" + c.Id, 0, new[] {
                new Tag(GameTag.CARDTYPE, (int)c.Type), new Tag(GameTag.CLASS, (int)c.Class),
                new Tag(GameTag.COLLECTIBLE, 1), new Tag(GameTag.CARD_SET, (int)CardSet.VANILLA),
                new Tag(GameTag.RARITY, (int)(c.Id == "CS2_235" || c.Id == "CS2_236" ? Rarity.COMMON : c.Rarity))
            }, new Dictionary<PlayReq, int>(), Array.Empty<string>(), Array.Empty<Tag>()));

        private readonly XElement root = new XElement("ClassicCatalog", new XAttribute("schema", 2));
        private readonly Dictionary<int, XElement> rows = new Dictionary<int, XElement>();

        public void AddCard(int dbf, string id, string name, string text)
        {
            var entity = new XElement("Entity", new XAttribute("CardID", id), new XAttribute("ID", dbf));
            rows.Add(dbf, entity);
            root.Add(entity);
            AddText(entity, 185, name);
            AddText(entity, 184, text);
            AddTag(dbf, 183, id == "VAN_NEW1_029e" ? 3 : 1646, false);
        }

        public void AddTag(int dbf, int tag, int value, bool reference)
        {
            if (rows.TryGetValue(dbf, out var entity))
                entity.Add(new XElement(reference ? "ReferencedTag" : "Tag", new XAttribute("enumID", tag),
                    new XAttribute("value", value)));
        }

        public void Install() => ClassicMatchCatalog.SetInstalledCatalog(Complete());

        public static string InstallPinned(string cacheFolder, Func<string, int, bool> installed, Func<InstalledClassicDefinitions> readInstalled)
            => PinnedClassicCatalog.Install(cacheFolder, installed, () => readInstalled().Complete());

        private XDocument Complete()
        {
            foreach (var row in rows) {
                string id = (string)row.Value.Attribute("CardID");
                if ((id == "VAN_EX1_170" || id == "VAN_EX1_522") &&
                    !row.Value.Elements("Tag").Any(t => (int)t.Attribute("enumID") == 363))
                    AddTag(row.Key, 363, 1, false);
            }
            return new XDocument(root);
        }

        public static void InstallCache(string path, Func<string, int, bool> installed)
        {
            var doc = ClassicMatchCatalog.ReadCache(path);
            CheckInstalledIds(doc, installed);
            ClassicMatchCatalog.SetInstalledCatalog(doc);
        }

        public static void InstallPinnedCache(string path, Func<string, int, bool> installed)
        {
            var doc = ClassicMatchCatalog.ReadPinnedCache(path);
            CheckInstalledIds(doc, installed);
            ClassicMatchCatalog.SetInstalledCatalog(doc);
        }

        internal static void CheckInstalledIds(XDocument doc, Func<string, int, bool> installed)
        {
            if (!doc.Root.Elements("Entity").All(e => installed((string)e.Attribute("CardID"), (int)e.Attribute("ID"))))
                throw new InvalidDataException("Classic cache does not match the installed client.");
        }

        public static void Disable() => ClassicMatchCatalog.Disable();

        private static void AddText(XElement entity, int tag, string text)
        {
            if (!string.IsNullOrEmpty(text))
                entity.Add(new XElement("Tag", new XAttribute("enumID", tag), new XAttribute("type", "String"), text));
        }
    }

    internal static class ClassicMatchCatalog
    {
        private static readonly Lazy<XDocument> Document = new Lazy<XDocument>(Read);
        private static readonly Lazy<HashSet<string>> Ids = new Lazy<HashSet<string>>(() => new HashSet<string>(
            Document.Value.Root.Elements("Entity").Select(e => (string)e.Attribute("CardID")), StringComparer.Ordinal));
        internal static bool Contains(string id) => Ids.Value.Contains(id);

        private static XDocument installed;
        private static Card[] prepared;

        internal static void SetInstalledCatalog(XDocument catalog)
        {
            if (Document.IsValueCreated)
                throw new InvalidOperationException("The engine loaded cards before the installed catalog was ready.");
            var cards = Validate(catalog);
            if (!cards.Any(c => c.Id == "VAN_EX1_tk9"))
                throw new InvalidDataException("Missing Classic Force of Nature token.");
            prepared = cards;
            installed = catalog;
        }

        internal static void Disable()
        {
            if (Document.IsValueCreated) return;
            prepared = Array.Empty<Card>();
            installed = new XDocument(new XElement("ClassicCatalog"));
        }

        private static XDocument Read()
        {
            if (installed != null) return installed;
            string path = Environment.GetEnvironmentVariable("SOLOSTONE_CLASSIC_MATCH_CACHE");
            if (string.IsNullOrEmpty(path)) return new XDocument(new XElement("ClassicCatalog"));
            return ReadPinnedCache(path);
        }

        internal static XDocument ReadPinnedCache(string path) => PinnedClassicCatalog.RequirePin(ReadCache(path));

        internal static XDocument ReadCache(string path)
        {
            var doc = XDocument.Load(path);
            if (doc.Root?.Name != "ClassicCatalog")
                throw new InvalidDataException("Unsupported Classic match catalog.");
            switch ((string)doc.Root.Attribute("schema"))
            {
                case "2": return doc;
                case "3": return ClassicFactsOverlay.Expand(doc.Root);
                default: throw new InvalidDataException("Unsupported Classic match catalog.");
            }
        }

        internal static Card[] Load()
        {
            if (Ids.Value.Count == 0) return Array.Empty<Card>();
            return prepared ?? Validate(Document.Value);
        }

        internal static Card[] Validate(XDocument document)
        {
            var cards = CardLoader.LoadDefinitions(document, overlay: true);
            if (cards.Length != 503 || cards.Select(c => c.AssetId).Distinct().Count() != 503 || cards.Select(c => c.Id).Distinct().Count() != 503 || cards.Count(c => c.Collectible) != 382 || cards.Any(c => !c.Id.StartsWith("VAN_", StringComparison.Ordinal) ||
                c.Set != (c.Id == "VAN_NEW1_029e" ? CardSet.EXPERT1 : CardSet.VANILLA) || c.AssetId <= 0))
                throw new InvalidDataException("Invalid Classic match definition.");
            return cards;
        }

        // 英雄技能表与变体→宿主卡别名表迁 facts/league/catalogs/（2026-12-21，id-debt 计划 A3）：
        // classic-hero-powers.json（vanilla 技能 id → [经典版技能, 升级版技能]）与 classic-base-ids.json（别名 → [宿主卡 id]）。
        // 纯数据表不再写在引擎里，维护只动 facts 文件；这里保留查表逻辑，取用方零改动。
        private static readonly (string Vanilla, string Power, string Upgrade)[] HeroPowers = LoadHeroPowers();
        private static readonly IReadOnlyDictionary<string, string> BaseAliases = LoadBaseAliases();

        private static (string Vanilla, string Power, string Upgrade)[] LoadHeroPowers()
        {
            if (!Catalogs.TryGet("classic-hero-powers", out var element))
                throw new InvalidOperationException("catalogs: classic-hero-powers is missing from facts/league/catalogs/.");
            var rows = new List<(string Vanilla, string Power, string Upgrade)>();
            foreach (var row in element.EnumerateObject())
            {
                var cells = row.Value.EnumerateArray(); // 每行两格：[经典版技能, 升级版技能]
                cells.MoveNext();
                var power = cells.Current.GetString();
                cells.MoveNext();
                rows.Add((row.Name, power, cells.Current.GetString()));
            }
            return rows.ToArray();
        }

        private static IReadOnlyDictionary<string, string> LoadBaseAliases()
        {
            if (!Catalogs.TryGet("classic-base-ids", out var element))
                throw new InvalidOperationException("catalogs: classic-base-ids is missing from facts/league/catalogs/.");
            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in element.EnumerateObject()) aliases[row.Name] = row.Value[0].GetString();
            return aliases;
        }

        internal static string BaseId(string classicId)
        {
            string id = classicId.Substring(4);
            foreach (var row in HeroPowers)
            {
                if (id == row.Power) return row.Vanilla;
                if (id == row.Power + "2") return row.Upgrade;
            }
            return BaseAliases.TryGetValue(id, out var alias) ? alias : id;
        }

        private static readonly Dictionary<string, Card> ScopedCards = new Dictionary<string, Card>(StringComparer.Ordinal);
        internal static IEnumerable<Card> ScopedDefinitions => ScopedCards.Values;
        internal static Card Resolve(Game game, Card card)
        {
            if (game?.FormatType != FormatType.FT_CLASSIC || card == null) return card;
            if (ScopedCards.TryGetValue(card.Id, out var variant)) return variant;
            if (Contains(card.Id)) return card;
            if (card.Id == "EX1_158t" && Contains("VAN_EX1_tk9b")) return Cards.FromId("VAN_EX1_tk9b");
            string id = "VAN_" + card.Id;
            if (Contains(id)) return ScopedCards.TryGetValue(id, out var scoped) ? scoped : Cards.FromId(id);
            foreach (var row in HeroPowers)
            {
                string power = "VAN_" + row.Power;
                if (card.Id == row.Vanilla && Contains(power)) return Cards.FromId(power);
                if (card.Id == row.Upgrade && Contains(power + "2")) return Cards.FromId(power + "2");
            }
            return card;
        }

        internal static void Bind(Dictionary<string, Card> cards)
        {
            if (Ids.Value.Count == 0) return;
            foreach (string songId in new[] { "PRO_001a", "PRO_001b" })
            {
                var song = cards[songId].Clone();
                ClassicCardRules.Apply(song);
                ScopedCards[songId] = song;
            }
            foreach (var id in Ids.Value)
            {
                var card = cards[id];
                // The embedded Ysera remains shared with existing non-Classic scripted encounters.
                if (id == "VAN_EX1_572" && card.Implemented) {
                    card = card.Clone();
                    ScopedCards[id] = card;
                }
                if (cards.TryGetValue(BaseId(id), out var original) && original.Implemented)
                {
                    card.UseBehaviourFrom(original);
                    // The client exposes Overload as a keyword flag. The engine's scripted
                    // definition carries the number of crystals its resource action locks.
                    if (card.HasOverload && original.HasOverload)
                        card.Overload = original.Overload;
                }
                card.Entourage = card.Entourage.Select(member => Contains("VAN_" + member) ? "VAN_" + member : member).ToArray();
                ClassicCardRules.Apply(card);
                Cards.DeclareLegacyPoolExclusion(card);
                if (card.Id == "VAN_EX1_571")
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new SummonTask(card: cards["VAN_EX1_tk9"], amount: 3, addToStack: true),
                        new SetGameTagTask(GameTag.CHARGE, 1, EntityType.STACK)) };
                if (card.Id == "VAN_EX1_tk9")
                    card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                        SingleTask = new DestroyTask(EntityType.SOURCE) } };
            }
        }
    }
}
