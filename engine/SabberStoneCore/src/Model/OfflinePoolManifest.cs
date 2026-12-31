using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Text;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Model
{
    /// <summary>Immutable membership and metadata, independent of registration order and Game state.</summary>
    public sealed class OfflinePoolManifest
    {
        private static readonly Lazy<OfflinePoolManifest> InstalledCache =
            new Lazy<OfflinePoolManifest>(() => OfflinePoolPolicy.Load().BuildManifest());
        internal static OfflinePoolManifest Installed => InstalledCache.Value;

        // 狂野联赛对局的清单（docs/WILD_LEAGUE_TRACKER.md 的 T1b）：已安装的清单，加上引擎里已有行为的狂野卡。
        // 首次用到时才建，所以 Cards 加载完之后才碰卡表。
        internal const string LeaguePolicyVersion = "wild-league/1";
        private static readonly Lazy<OfflinePoolManifest> LeagueCache =
            new Lazy<OfflinePoolManifest>(() => Loader.LeaguePools.Build(Installed));
        /// <summary>联赛对局的清单。只在 <see cref="Config.GameConfig.WildLeague"/> 的对局里用，由 <see cref="Loader.LeaguePools.Build"/> 生成。</summary>
        internal static OfflinePoolManifest League => LeagueCache.Value;
        private const string RotationPolicy = "league-standard/1";
        private static readonly Lazy<OfflinePoolManifest> RotationCache =
            new Lazy<OfflinePoolManifest>(() => Loader.LeaguePools.BuildStandard(Installed));
        /// <summary>按联赛轮换表生成标准清单，保留原清单供旧快照校验。</summary>
        internal static OfflinePoolManifest Rotation => RotationCache.Value;
        /// <summary>Past 里是全部已实现的狂野卡：带 Standard 范围的效果在这种清单上等于 Wild 范围。</summary>
        internal bool Wild { get; }

        public const int CurrentSchemaVersion = 1;
        public const string CurrentSamplingVersion = "partial-fisher-yates/1";
        public int SchemaVersion => CurrentSchemaVersion;
        public string PolicyVersion { get; }
        public string SamplingVersion { get; }
        public IReadOnlyList<string> Sets { get; }
        [field: NonSerialized] public int NewestSetId { get; }
        public IReadOnlyList<string> PackEligibleSets => Array.AsReadOnly(Sets.Where(s => s != "CORE").ToArray());
        public IReadOnlyList<OfflinePoolPolicy.Member> Standard { get; }
        public IReadOnlyList<OfflinePoolPolicy.Member> Past { get; }
        public string CatalogDigest { get; }
        public string Hash { get; }

        internal static Card Definition(OfflinePoolPolicy.Member member)
        {
            var card = Cards.FromId(member.CardId);   // 卡表是唯一数据源：成员发的就是注册表那张（2026-12-21 双版本退役）
            if (member.Scope != "Past" || member.Type != "SPELL" ||
                !member.Tags.TryGetValue((int)GameTag.SPELL_SCHOOL, out int school) || card[GameTag.SPELL_SCHOOL] == school)
                return card;
            // Generated historical spells need current schools without changing frozen legacy definitions.
            var qualified = card.Clone();
            qualified.Tags[GameTag.SPELL_SCHOOL] = school;
            return qualified;
        }

        private static readonly Lazy<OfflinePoolManifest> ClassicCache = new Lazy<OfflinePoolManifest>(() =>
            new OfflinePoolManifest(Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_CLASSIC)).OrderBy(c => c.AssetId).ToArray()));
        internal static OfflinePoolManifest Classic => ClassicCache.Value;

        private OfflinePoolManifest(Card[] cards)
        {
            if (cards.Length == 0) throw new InvalidDataException("Classic match catalog is missing.");
            PolicyVersion = "classic-v2"; SamplingVersion = CurrentSamplingVersion;
            NewestSetId = (int)CardSet.VANILLA; Sets = Array.AsReadOnly(new[] { "VANILLA" });
            Standard = Array.AsReadOnly(cards.Select(c => new OfflinePoolPolicy.Member(c)).ToArray());
            Past = Array.Empty<OfflinePoolPolicy.Member>();
            var metadata = new StringBuilder();
            foreach (var card in Cards.All.Where(c => Loader.ClassicMatchCatalog.Contains(c.Id)).OrderBy(c => c.AssetId))
            {
                Record(metadata, "card", card.Id, Number(card.AssetId));
                foreach (var tag in card.Tags.OrderBy(t => t.Key))
                    Record(metadata, "tag", Number((int)tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        internal OfflinePoolManifest(OfflinePoolPolicy policy, string policyVersion, string samplingVersion)
        {
            PolicyVersion = policyVersion; SamplingVersion = samplingVersion;
            Sets = Array.AsReadOnly(policy.Sets.ToArray());
            var selectedMeta = policy.Metas.SingleOrDefault(m => m.Id == policy.ActiveMetaId);
            // Frozen v1 catalogs predate meta metadata and always used Black Empire.
            NewestSetId = selectedMeta == null ? 1994 : selectedMeta.SetIds[policy.NewestSet];
            var members = policy.Members.OrderBy(m => m.DbfId).ToArray();
            if (members.Select(m => m.DbfId).Distinct().Count() != members.Length ||
                members.Select(m => m.CardId).Distinct(StringComparer.Ordinal).Count() != members.Length)
                throw new InvalidDataException("Duplicate/conflicting manifest identity");
            Standard = Array.AsReadOnly(members.Where(m => m.Scope == "Standard").ToArray());
            Past = Array.AsReadOnly(members.Where(m => m.Scope == "Past").ToArray());

            var metadata = new StringBuilder("offline-pool-metadata\n");
            Record(metadata, "client-build", policy.ClientBuild);
            if (policy.ActiveMetaId != null) Record(metadata, "active-meta", policy.ActiveMetaId);
            foreach (var meta in policy.Metas.OrderBy(m => m.Id, StringComparer.Ordinal))
            {
                Record(metadata, "meta", meta.Id);
                Record(metadata, "meta-newest-set", meta.NewestSet);
                foreach (var set in meta.Sets) Record(metadata, "meta-set", set, Number(meta.SetIds[set]));
                foreach (var id in meta.ExtraCards.OrderBy(id => id, StringComparer.Ordinal))
                    Record(metadata, "meta-extra-card", id, Number(meta.ExtraCardSetIds[id]));
            }
            foreach (var pair in policy.SourceHashes.OrderBy(p => p.Key, StringComparer.Ordinal))
                Record(metadata, "source", pair.Key, pair.Value);
            foreach (var m in members)
            {
                Record(metadata, "member", Number(m.DbfId), m.CardId, m.Scope, m.Set, m.Type, Number(m.Cost), m.Rarity, m.SpellSchool);
                Record(metadata, "classes", m.Classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                Record(metadata, "races", m.Races.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                foreach (var tag in m.Tags.OrderBy(p => p.Key)) Record(metadata, "tag", Number(tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        // 联赛清单：成员由 LeaguePools 挑好，这里只负责摘要。扩展包和最新扩展包照抄已安装的清单，
        // 所以开包这些按扩展包算的东西不受影响。
        internal OfflinePoolManifest(OfflinePoolManifest installed, IReadOnlyList<OfflinePoolPolicy.Member> standard,
            IReadOnlyList<OfflinePoolPolicy.Member> past, bool wild = true)
        {
            PolicyVersion = wild ? LeaguePolicyVersion : RotationPolicy;
            SamplingVersion = CurrentSamplingVersion; Wild = wild;
            Sets = installed.Sets; NewestSetId = installed.NewestSetId;
            Standard = standard; Past = past;
            var metadata = new StringBuilder("offline-pool-metadata\n");
            Record(metadata, "installed-catalog", installed.CatalogDigest);
            foreach (var m in Standard.Concat(Past))
            {
                Record(metadata, "member", Number(m.DbfId), m.CardId, m.Scope, m.Set, m.Type, Number(m.Cost), m.Rarity, m.SpellSchool);
                Record(metadata, "classes", m.Classes.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                Record(metadata, "races", m.Races.OrderBy(s => s, StringComparer.Ordinal).ToArray());
                foreach (var tag in m.Tags.OrderBy(p => p.Key)) Record(metadata, "tag", Number(tag.Key), Number(tag.Value));
            }
            CatalogDigest = Sha256(metadata.ToString());
            Hash = Sha256(CanonicalText());
        }

        // UTF-8 without BOM, LF records, explicit labels, invariant numbers. Each field is
        // byte-length-prefixed (length:value), so even embedded separators cannot alias.
        internal string CanonicalText()
        {
            var text = new StringBuilder("offline-pool-manifest\n");
            Record(text, "schema", Number(SchemaVersion));
            Record(text, "policy", PolicyVersion);
            Record(text, "sampling", SamplingVersion);
            Record(text, "sets", Sets.ToArray());
            Record(text, "catalog-sha256", CatalogDigest);
            Record(text, "standard", Number(Standard.Count));
            foreach (var m in Standard) Record(text, "member", Number(m.DbfId), m.CardId);
            Record(text, "past", Number(Past.Count));
            foreach (var m in Past) Record(text, "member", Number(m.DbfId), m.CardId);
            return text.ToString();
        }

        internal static OfflinePoolManifest ValidateInstalled(string policyVersion, string manifestHash)
        {
            try
            {
                var installed = policyVersion == LeaguePolicyVersion ? League : policyVersion == RotationPolicy ? Rotation
                    : policyVersion == "classic-v2" ? Classic : Installed;
                if (policyVersion != installed.PolicyVersion || manifestHash != installed.Hash)
                    throw new SerializationException("Snapshot offline pool policy/hash missing or mismatched.");
                return installed;
            }
            catch (InvalidDataException error)
            {
                throw new SerializationException("Invalid installed offline pool manifest.", error);
            }
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static void Record(StringBuilder text, string label, params string[] fields)
        {
            text.Append(label);
            foreach (var field in fields) text.Append(' ').Append(Number(Encoding.UTF8.GetByteCount(field))).Append(':').Append(field);
            text.Append('\n');
        }
        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
