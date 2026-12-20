using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// 狂野联赛的卡，在自带的卡牌文件之后读入。定义来自 hs_game_bot 的卡表，由 tools/gen_league_facts.py 生成
    /// （见 facts/league/README.md）：wild.json 是自带文件里没有的卡，wild-patch.json 是印出来数值不一样的卡。
    /// 自带文件保持冻结：新卡和别的卡一样进注册表；校正卡保留原来的 ID、写好的行为和卡表不带的标签，
    /// 只在开了 WildLeague 的对局里存在。
    /// </summary>
    internal static class LeagueFacts
    {
        internal const string Meta = "league-wild";
        internal static readonly CardFacts.Document Cards = Read("wild.json");
        internal static readonly CardFacts.Document Patch = Read("wild-patch.json");

        // 后补进注册表的联赛卡 id（AddTo 填；CardLoader 在 Cards 静态构建之前调用，时序在池构建之前）。
        private static readonly HashSet<string> LeagueAddedIds = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>这张卡是联赛后补进注册表的（wild.json 行）：老式随机池不收（口径见 Cards.InLegacyRandomPools）。</summary>
        internal static bool IsLeagueAdded(string cardId) => LeagueAddedIds.Contains(cardId);

        /// <summary>这张卡在联赛的卡表文件里有一行（新卡 wild.json 或校正行 wild-patch.json）。</summary>
        internal static bool HasCardTableRow(string cardId)
        {
            for (int i = 0; i < Cards.Overlay.Cards.Length; i++)
                if (Cards.Overlay.Cards[i].CardId == cardId) return true;
            for (int i = 0; i < Patch.Overlay.Cards.Length; i++)
                if (Patch.Overlay.Cards[i].CardId == cardId) return true;
            return false;
        }

        private static CardFacts.Document Read(string file)
        {
            using (Stream stream = typeof(LeagueFacts).Assembly.GetManifestResourceStream(
                "SabberStoneCore.Resources.Facts.League." + file))
                return CardFacts.Read(stream, Meta);
        }

        /// <summary>
        /// 自带文件里没有的卡，接在 <paramref name="known"/> 后面返回。它们对每一局都在注册表里，但不进任何池，
        /// 所以只有牌表或脚本点到它时，一局对局才会遇到它。
        /// </summary>
        internal static Card[] AddTo(Card[] known)
        {
            var ids = new HashSet<string>(known.Select(c => c.Id), StringComparer.Ordinal);
            var assets = new HashSet<int>(known.Select(c => c.AssetId));
            var added = new Card[Cards.Overlay.Cards.Length];
            for (int i = 0; i < added.Length; i++)
            {
                ClientOverlay.Definition definition = Cards.Overlay.Cards[i];
                if (definition.Tags == null || !definition.Tags.ContainsKey("202")
                    || !definition.Tags.ContainsKey("183") || !definition.Tags.ContainsKey("321"))
                    throw new InvalidDataException("League card missing type/set/collectible: " + definition.CardId);
                if (string.IsNullOrWhiteSpace(definition.CardId) || !ids.Add(definition.CardId))
                    throw new InvalidDataException("League card id collision: " + definition.CardId);
                if (definition.DbfId <= 0 || !assets.Add(definition.DbfId))
                    throw new InvalidDataException("League card dbfId collision: " + definition.CardId);
                added[i] = ClientOverlay.CreateCard(definition);
                LeagueAddedIds.Add(definition.CardId);
            }
            var result = new Card[known.Length + added.Length];
            known.CopyTo(result, 0);
            added.CopyTo(result, known.Length);
            return result;
        }

        private static readonly Dictionary<string, Card> Corrected = new Dictionary<string, Card>(StringComparer.Ordinal);

        /// <summary>
        /// 给每张校正卡建一份校正版，在自带的卡都有了行为之后调用。校正版从不进注册表，只能经 <see cref="Resolve"/> 拿到。
        /// </summary>
        internal static void Bind(IReadOnlyDictionary<string, Card> cards)
        {
            foreach (ClientOverlay.Definition patch in Patch.Overlay.Cards)
            {
                if (!cards.TryGetValue(patch.CardId, out var shipped) || Corrected.ContainsKey(patch.CardId))
                    throw new InvalidDataException("Invalid league patch: " + patch.CardId);
                Corrected.Add(patch.CardId, Correct(shipped, patch));
            }
        }

        /// <summary>按卡牌 ID 取校正版。联赛池给校正卡记账时用，那时还没有对局。</summary>
        internal static bool TryGetCorrected(string id, out Card card) => Corrected.TryGetValue(id, out card);

        /// <summary>一局对局的规则该给 <paramref name="card"/> 用的定义：狂野联赛对局用校正版，其余对局原样返回。</summary>
        internal static Card Resolve(Game game, Card card)
        {
            if (game != null && game.WildLeague && card != null && Corrected.TryGetValue(card.Id, out var corrected))
                return corrected;
            return card;
        }

        // 印出来的数值用卡表的；行为、出牌条件和卡表不带的标签用原卡的。所属扩展包也用原卡的：
        // 卡表把其中四张归在引擎没有的扩展包里，另一张归得和自带文件不一样。
        private static Card Correct(Card shipped, ClientOverlay.Definition patch)
        {
            if (shipped.AssetId != patch.DbfId)
                throw new InvalidDataException("League patch changes card identity: " + patch.CardId);
            // 整数标签合成一份：原卡的打底下，卡表带的覆盖上去。名字和文本是字符串，单独加在后面。
            var tags = new Dictionary<GameTag, int>(shipped.Tags);
            foreach (Tag tag in patch.Entity.Tags)
                if (tag.GameTag != GameTag.CARDNAME && tag.GameTag != GameTag.CARDTEXT && tag.GameTag != GameTag.CARD_SET)
                    tags[tag.GameTag] = (int)tag.TagValue;
            var printed = tags.OrderBy(pair => pair.Key).Select(pair => new Tag(pair.Key, (TagValue)pair.Value)).ToList();
            printed.Add(new Tag(GameTag.CARDNAME, patch.Name));
            printed.Add(new Tag(GameTag.CARDTEXT, patch.Text));
            var card = CardLoader.Build(new CardFacts.Entity {
                Id = shipped.Id, AssetId = shipped.AssetId, Tags = printed.ToArray(),
                ReferencedTags = patch.Entity.ReferencedTags ?? Array.Empty<Tag>()
            }, overlay: true);
            card.UseBehaviourFrom(shipped);
            card.Implemented = shipped.Implemented;      // 复制行为会把它标成已实现，这里以原卡的结论为准
            card.FactsVersion = patch.Version;           // 校正版是卡表这一版，指纹取校正行的
            return card;
        }
    }
}
