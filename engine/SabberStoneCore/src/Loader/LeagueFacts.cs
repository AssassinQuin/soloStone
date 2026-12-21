using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// 狂野联赛的卡，在自带的卡牌文件之后读入。定义来自 HearthstoneJSON 卡表（facts/league/source/），由 tools/gen_league_facts.py 生成
    /// （见 facts/league/README.md）：卡表（狂野）是唯一数据源，引擎里每张卡只有一份定义——自带文件里没有的卡进 wild.json；
    /// 自带文件里与卡表不一致的行，由同一管线的基文件刷新步骤（gen_league_facts.py --refresh-base）直接写成卡表值，
    /// 不再有第二份校正定义（2026-12-21 负责人拍板：双版本机制退役，运行时校正克隆、Corrected 标记都删了）。
    /// 自带文件保持「不改手」：行由工具重生成，刷新过的行带 fp（卡表版本指纹，CardLoader.Build 记进 FactsVersion）。
    /// </summary>
    internal static class LeagueFacts
    {
        internal const string Meta = "league-wild";
        internal static readonly CardFacts.Document Cards = Read("wild.json");

        // 后补进注册表的联赛卡 id：直接由 wild.json 行派生（AddTo 逐行登记的正是同一批 id），静态初始化即完整，
        // 没有「CardLoader 先跑」的时序耦合。
        private static readonly HashSet<string> WildRowIds = new HashSet<string>(
            Cards.Overlay.Cards.Select(c => c.CardId), StringComparer.Ordinal);

        /// <summary>这张卡是联赛后补进注册表的（wild.json 行）：老式随机池不收（口径见 Cards.InLegacyRandomPools）。</summary>
        internal static bool IsLeagueAdded(string cardId) => WildRowIds.Contains(cardId);

        /// <summary>这张卡在联赛的卡表文件里有一行（wild.json 行；基文件里刷新过的行由行的 fp 记账，不在这里）。</summary>
        internal static bool HasCardTableRow(string cardId) => WildRowIds.Contains(cardId);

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
            }
            var result = new Card[known.Length + added.Length];
            known.CopyTo(result, 0);
            added.CopyTo(result, known.Length);
            return result;
        }

        /// <summary>
        /// 卡表（狂野）在引擎里的全部行：wild.json 的联赛新卡行，加上基文件里刷新过的行（带的 fp，
        /// 主体段与叠加段都算；叠加段的行本身就是 Definition，主体段的行包一层）。数据一致断言（league-facts）
        /// 和静态扫描（provenance、league-discover-event）共用；基文件里没有 fp 的行不经这里——它们与卡表的
        /// 一致性由生成器的差异报告管（tools/gen_league_facts.py）。
        /// </summary>
        internal static List<ClientOverlay.Definition> CardTableRows()
        {
            var rows = new List<ClientOverlay.Definition>(Cards.Overlay.Cards.Length + 64);
            rows.AddRange(Cards.Overlay.Cards);
            foreach (CardFacts.Entity entity in CardFacts.Embedded.Cards)
                if (entity.Version != null)
                    rows.Add(RowFrom(entity));
            foreach (ClientOverlay.Definition definition in CardFacts.Embedded.Overlay.Cards)
                if (definition.Version != null)
                    rows.Add(definition);
            return rows;
        }

        // 基文件主体段的行没有 Definition 外衣：名字和文本是实体标签里的 CARDNAME/CARDTEXT，数值标签装回
        // 叠加段行的 "标签号 → 值" 字典（CardFacts.Read 对叠加段行的同一形状）。
        private static ClientOverlay.Definition RowFrom(CardFacts.Entity entity)
        {
            var row = new ClientOverlay.Definition {
                CardId = entity.Id, DbfId = entity.AssetId, Entity = entity, Version = entity.Version,
                Tags = new Dictionary<string, int>(), ReferencedTags = new Dictionary<string, int>()
            };
            foreach (Tag tag in entity.Tags)
            {
                if (tag.GameTag == GameTag.CARDNAME) { row.Name = (string)tag.TagValue; continue; }
                if (tag.GameTag == GameTag.CARDTEXT) { row.Text = (string)tag.TagValue; continue; }
                row.Tags[((int)tag.GameTag).ToString(CultureInfo.InvariantCulture)] = (int)tag.TagValue;
            }
            foreach (Tag tag in entity.ReferencedTags ?? Array.Empty<Tag>())
                row.ReferencedTags[((int)tag.GameTag).ToString(CultureInfo.InvariantCulture)] = (int)tag.TagValue;
            return row;
        }
    }
}
