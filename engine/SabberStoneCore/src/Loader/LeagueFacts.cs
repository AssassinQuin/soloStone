using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// Wild league cards, merged after the shipped card file. Their definitions come from the hs_game_bot card
    /// table through tools/gen_league_facts.py (facts/league/README.md): wild.json holds cards the shipped file
    /// does not have, wild-patch.json holds cards whose printed values differ there. The shipped file stays
    /// frozen; a corrected card keeps its id, its scripted behaviour and every tag the card table does not carry.
    /// </summary>
    internal static class LeagueFacts
    {
        internal const string Meta = "league-wild";
        internal static readonly CardFacts.Document Cards = Read("wild.json");
        internal static readonly CardFacts.Document Patch = Read("wild-patch.json");

        private static CardFacts.Document Read(string file)
        {
            using (Stream stream = typeof(LeagueFacts).Assembly.GetManifestResourceStream(
                "SabberStoneCore.Resources.Facts.League." + file))
                return CardFacts.Read(stream, Meta);
        }

        internal static Card[] Apply(Card[] shipped)
        {
            var ids = new HashSet<string>(shipped.Select(c => c.Id), StringComparer.Ordinal);
            var assets = new HashSet<int>(shipped.Select(c => c.AssetId));
            var patches = new Dictionary<string, ClientOverlay.Definition>(StringComparer.Ordinal);
            foreach (ClientOverlay.Definition patch in Patch.Overlay.Cards)
                if (!patches.TryAdd(patch.CardId, patch) || !ids.Contains(patch.CardId))
                    throw new InvalidDataException("Invalid league patch: " + patch.CardId);
            var result = new List<Card>(shipped.Length + Cards.Overlay.Cards.Length);
            result.AddRange(shipped.Select(card => patches.TryGetValue(card.Id, out var patch) ? Corrected(card, patch) : card));
            foreach (ClientOverlay.Definition definition in Cards.Overlay.Cards)
            {
                if (definition.Tags == null || !definition.Tags.ContainsKey("202")
                    || !definition.Tags.ContainsKey("183") || !definition.Tags.ContainsKey("321"))
                    throw new InvalidDataException("League card missing type/set/collectible: " + definition.CardId);
                if (string.IsNullOrWhiteSpace(definition.CardId) || !ids.Add(definition.CardId))
                    throw new InvalidDataException("League card id collision: " + definition.CardId);
                if (definition.DbfId <= 0 || !assets.Add(definition.DbfId))
                    throw new InvalidDataException("League card dbfId collision: " + definition.CardId);
                result.Add(ClientOverlay.CreateCard(definition));
            }
            return result.ToArray();
        }

        private static Card Corrected(Card shipped, ClientOverlay.Definition patch)
        {
            // Printed values are the card table's; behaviour, play requirements and tags the table does not
            // carry are filled in later by the same steps as for any other card, looked up by card id.
            if (shipped.AssetId != patch.DbfId)
                throw new InvalidDataException("League patch changes card identity: " + patch.CardId);
            var tags = new Dictionary<GameTag, int>(shipped.Tags);
            foreach (Tag tag in patch.Entity.Tags)
                if (tag.GameTag != GameTag.CARDNAME && tag.GameTag != GameTag.CARDTEXT) tags[tag.GameTag] = (int)tag.TagValue;
            var printed = tags.OrderBy(pair => pair.Key).Select(pair => new Tag(pair.Key, (TagValue)pair.Value)).ToList();
            printed.Add(new Tag(GameTag.CARDNAME, patch.Name));
            printed.Add(new Tag(GameTag.CARDTEXT, patch.Text));
            var card = CardLoader.Build(new CardFacts.Entity {
                Id = shipped.Id, AssetId = shipped.AssetId, Tags = printed.ToArray(),
                ReferencedTags = patch.Entity.ReferencedTags ?? Array.Empty<Tag>()
            }, overlay: true);
            card.UseBehaviourFrom(shipped);
            card.Implemented = shipped.Implemented;      // the behaviour copy marks it implemented; modules decide that later
            return card;
        }
    }
}
