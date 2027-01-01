using System.Runtime.CompilerServices;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace LeagueSim;

/// <summary>
/// 环境统计文件（data/league/wild-meta-2026-12.json）里的原型表：名字、职业、该职业里的占比（万分比的整数）、
/// 主牌表（去重的卡牌 ID）、卡组画像。次序 = 文件里 archetypes 的次序：它同时是候选卡组八行的排法、deck 张量的取值、
/// 样本文件头原型词表的次序（价值网络评估器设计第 1、2 节）。
/// <para>模拟器启动时装载（Program.Main）；没装载（比如 proof 里编一局没有原型的局）时 ForClass 给空，
/// 候选行全空、deck 全是 -1。一个职业的原型多于 <see cref="MaxCandidates"/> 时装载即报错，不截断。
/// 装载要么整体成功要么不动旧表：装载失败后旧表照常用（proof 钉住这一点）。</para>
/// </summary>
public static class Archetypes
{
    /// <summary>一个职业的原型多于这个数时装载即报错，不截断。与观测的候选行数同源
    /// （<see cref="Observation.MaxCandidates"/>）：观测只有这么多行，超出的原型在编码时会被静默截掉，闸挪到装载挡住。</summary>
    public const int MaxCandidates = Observation.MaxCandidates;

    public sealed class Entry
    {
        public string Name { get; }
        /// <summary>统计文件里的职业写法（「Warlock」）。</summary>
        public string Class { get; }
        /// <summary>这个原型在该职业里的占比，万分比的整数（0.4928 → 4928）。</summary>
        public int Share { get; }
        /// <summary>主牌表（统计文件的 card_ids），去重，文件里的次序。</summary>
        public IReadOnlyList<string> CardIds { get; }
        /// <summary>这套主牌表的卡组画像（52 个数，<see cref="Profile"/> 的排法）。主牌表去重没有张数：
        /// 槽 1（单卡最多几张）由装载时版本牌表里见到的最多张数补上（见 <see cref="Load"/>），没有版本牌表的原型是 1。</summary>
        public short[] Profile { get; }

        /// <summary>对手时钟曲线（<see cref="TurnClock"/>，装载时按原型名从对手时钟目录 join）：SOLOSTONE_OPP_CLOCK
        /// 开时写进候选行 6–11 格，关时格子恒零、观测与没有这特征时逐位一致。</summary>
        public TurnClock Clock { get; }

        private readonly HashSet<string> _cardIdSet;

        public Entry(string name, string cardClass, int share, IReadOnlyList<string> cardIds, TurnClock clock = default)
        {
            Name = name;
            Class = cardClass;
            Share = share;
            CardIds = cardIds;
            Profile = Archetypes.Profile(cardIds);
            _cardIdSet = new HashSet<string>(cardIds, StringComparer.Ordinal);
            Clock = clock;
        }

        /// <summary>一张卡在不在这套主牌表里。</summary>
        public bool Contains(string cardId) => _cardIdSet.Contains(cardId);
    }

    /// <summary>对手时钟曲线（对手时钟目录 opponent-turn-clock 的一行，按原型名 join）：一条原型出场对局的终结回合分布。
    /// 回合三数在装载时 Clip 0–99，两个占比编成万分比（候选行 9、10 格与 belief 第 5 格同口径）——观测写格是直拷。
    /// 目录没有这条原型（普查没跟上是常态）是 default：HasCurve=false，候选行六格全零，has_curve 位就是「无先验」的标记。</summary>
    public readonly struct TurnClock
    {
        /// <summary>目录里有这条原型：候选行第 11 格的 has_curve 位。</summary>
        public bool HasCurve { get; }
        /// <summary>终结回合的 p25、p50、p75（回合数，Clip 0–99；候选行 6–8 格）。</summary>
        public int P25 { get; }
        public int P50 { get; }
        public int P75 { get; }
        /// <summary>19 回合内结束、30 回合还没结束的占比，万分比 0–10000（候选行 9、10 格）。</summary>
        public int Le19Share { get; }
        public int Ge30Share { get; }

        public TurnClock(bool hasCurve, int p25, int p50, int p75, int le19Share, int ge30Share)
        {
            HasCurve = hasCurve;
            P25 = p25;
            P50 = p50;
            P75 = p75;
            Le19Share = le19Share;
            Ge30Share = ge30Share;
        }
    }

    /// <summary>一副版本牌表的多重集（牌表里的 30/40 张按卡牌 ID 数出来），给我的卡组行做原型匹配。</summary>
    private sealed class VersionList
    {
        public readonly int ArchIndex;
        public readonly int Size;
        public readonly int MaxCopies;
        public readonly IReadOnlyDictionary<string, int> Counts;
        /// <summary>统计文件里这副牌表的局数（versions 里的 games）：世界抽样按局数占比抽一套（设计第 2 节）。</summary>
        public readonly int Games;

        public VersionList(int archIndex, int size, int maxCopies, IReadOnlyDictionary<string, int> counts, int games)
        {
            ArchIndex = archIndex;
            Size = size;
            MaxCopies = maxCopies;
            Counts = counts;
            Games = games;
        }
    }

    /// <summary>一副版本牌表的公开视图：多重集（卡牌 ID、张数）和局数权重。世界抽样（WorldSampler）用。</summary>
    public sealed class VersionListInfo
    {
        public IReadOnlyList<(string Id, int Count)> Cards;
        public int Games;
    }

    private static IReadOnlyList<Entry> _table = Array.Empty<Entry>();
    private static Dictionary<string, IReadOnlyList<Entry>> _byClass = new(StringComparer.Ordinal);
    private static IReadOnlyList<VersionList> _versions = Array.Empty<VersionList>();

    /// <summary>全部原型，统计文件的次序。</summary>
    public static IReadOnlyList<Entry> Table => _table;

    /// <summary>一个原型的序号（就是 deck 张量里写的那个值）；表里没有是 -1。</summary>
    public static int IndexOf(string name)
    {
        for (int i = 0; i < _table.Count; i++)
            if (_table[i].Name == name) return i;
        return -1;
    }

    /// <summary>一个职业（卡牌的 Class 枚举或统计文件的写法都行）的全部原型，统计文件的次序。没有原型给空。</summary>
    public static IReadOnlyList<Entry> ForClass(CardClass heroClass) => ForClass(heroClass.ToString());

    public static IReadOnlyList<Entry> ForClass(string className) =>
        _byClass.TryGetValue(Normalize(className), out IReadOnlyList<Entry> found) ? found : Array.Empty<Entry>();

    /// <summary>职业名归一化：只留字母和数字、小写（统计文件写「Death Knight」，卡表枚举是 DEATHKNIGHT）。</summary>
    public static string Normalize(string className)
    {
        var builder = new System.Text.StringBuilder(className.Length);
        foreach (char ch in className)
            if (char.IsLetterOrDigit(ch)) builder.Append(char.ToLowerInvariant(ch));
        return builder.ToString();
    }

    /// <summary>
    /// 一个原型的全部版本牌表（<see cref="Table"/> 的序号），装载的次序。空 = 该原型没有版本牌表（没装载、
    /// 序号出界同样给空）。每副给多重集（卡牌 ID、张数）和局数（统计文件 versions 里的 games）：
    /// 世界抽样（WorldSampler）按局数占比抽一套、按对方公开的牌排除（搜索抽世界的设计第 2 节）。
    /// </summary>
    public static IReadOnlyList<VersionListInfo> VersionLists(int archetypeIndex)
    {
        List<VersionListInfo> found = null;
        if (archetypeIndex >= 0 && archetypeIndex < _table.Count)
            foreach (VersionList version in _versions)
                if (version.ArchIndex == archetypeIndex)
                    (found ??= new List<VersionListInfo>()).Add(new VersionListInfo
                    {
                        Cards = version.Counts.Select(pair => (Id: pair.Key, Count: pair.Value)).ToList(),
                        Games = version.Games,
                    });
        if (found == null) return Array.Empty<VersionListInfo>();
        return found;
    }

    /// <summary>
    /// 从环境统计文件装载原型表。一个职业的原型多于 <see cref="MaxCandidates"/> 时抛出，不装载；版本牌表解不开也抛出，
    /// 同样不装载。装成功的同时把文件里带 code 的版本牌表算成多重集（<see cref="OwnDeck"/> 的原型匹配用），
    /// 把每套主牌表画像的「单卡最多几张」补成版本牌表里见到的最多张数，并把对手时钟目录按原型名 join 进
    /// <see cref="Entry.Clock"/>（目录整个缺了按全零曲线处理，不报错）。
    /// </summary>
    public static void Load(string metaPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(metaPath));
        var entries = new List<Entry>();
        var byClass = new Dictionary<string, List<Entry>>(StringComparer.Ordinal);
        // 对手时钟曲线按原型名 join（catalog opponent-turn-clock，CatalogsProof 闸转录）：目录整个缺了按缺省处理
        // （全零曲线），不报错；单条原型缺行是常态（普查没跟上），HasCurve=false 就是给网络区分「无先验」的位（设计第 1 节）。
        var clockByName = new Dictionary<string, TurnClock>(StringComparer.Ordinal);
        if (Catalogs.TryGet("opponent-turn-clock", out var clockCatalog)
            && clockCatalog.TryGetProperty("archetypes", out var clockRows))
            foreach (var row in clockRows.EnumerateObject())
                clockByName[row.Name] = new TurnClock(true,
                    Math.Clamp(row.Value.GetProperty("p25").GetInt32(), 0, 99),
                    Math.Clamp(row.Value.GetProperty("p50").GetInt32(), 0, 99),
                    Math.Clamp(row.Value.GetProperty("p75").GetInt32(), 0, 99),
                    ShareInTenThousandths(row.Value, "le19_share"),
                    ShareInTenThousandths(row.Value, "ge30_share"));

        // 每副带 code 的版本牌表的局数（versions 里的 games，负数当 0），按文件里的次序收下来——
        // 和下面 DeckList.AllFromMetaFile 的次序一一对上（都是原型按文件的次序、版本在原型里的次序）。
        var gamesByDeck = new List<int>();
        foreach (var archetype in document.RootElement.GetProperty("archetypes").EnumerateArray())
        {
            string name = archetype.GetProperty("name").GetString() ?? "";
            string cardClass = archetype.TryGetProperty("card_class", out var row) ? row.GetString() ?? "" : "";
            int share = archetype.TryGetProperty("share_class", out var shareRow) && shareRow.ValueKind == JsonValueKind.Number
                ? (int)Math.Round(shareRow.GetDouble() * 10000) : 0;
            var cardIds = new List<string>();
            if (archetype.TryGetProperty("card_ids", out var ids) && ids.ValueKind == JsonValueKind.Array)
                foreach (var id in ids.EnumerateArray())
                    if (id.ValueKind == JsonValueKind.String) cardIds.Add(id.GetString() ?? "");
            var entry = new Entry(name, cardClass, share, cardIds, clockByName.GetValueOrDefault(name));
            entries.Add(entry);
            string key = Normalize(cardClass);
            if (!byClass.TryGetValue(key, out var list)) byClass[key] = list = new List<Entry>();
            list.Add(entry);
            if (archetype.TryGetProperty("versions", out var versionRows))
                foreach (var versionRow in versionRows.EnumerateArray())
                    if (versionRow.TryGetProperty("code", out _))
                        gamesByDeck.Add(versionRow.TryGetProperty("games", out var gamesRow)
                            && gamesRow.ValueKind == JsonValueKind.Number ? Math.Max(0, gamesRow.GetInt32()) : 0);
        }
        foreach (var pair in byClass)
            if (pair.Value.Count > MaxCandidates)
                throw new InvalidOperationException(
                    $"the meta file has {pair.Value.Count} archetypes of {pair.Value[0].Class}, more than the {MaxCandidates} candidate rows");
        var nameToIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++) nameToIndex[entries[i].Name] = i;
        var versions = new List<VersionList>();
        var copiesByArchetype = new Dictionary<string, int>(StringComparer.Ordinal);
        int deckIndex = 0;
        foreach (DeckList deck in DeckList.AllFromMetaFile(metaPath))
        {
            int games = deckIndex < gamesByDeck.Count ? gamesByDeck[deckIndex] : 0;
            deckIndex++;
            if (!nameToIndex.TryGetValue(deck.Archetype, out int arch)) continue;
            var counts = deck.Cards.GroupBy(card => card.Id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count());
            int maxCopies = counts.Count == 0 ? 1 : counts.Values.Max();
            versions.Add(new VersionList(arch, deck.Cards.Count, maxCopies, counts, games));
            if (!copiesByArchetype.TryGetValue(deck.Archetype, out int seen) || maxCopies > seen)
                copiesByArchetype[deck.Archetype] = maxCopies;
        }
        foreach (Entry entry in entries)
            if (copiesByArchetype.TryGetValue(entry.Name, out int copies)) entry.Profile[1] = (short)copies;
        _table = entries.ToArray();
        _byClass = byClass.ToDictionary(pair => pair.Key, pair => pair.Value as IReadOnlyList<Entry>);
        _versions = versions;
    }

    /// <summary>对手时钟特征开关（SOLOSTONE_OPP_CLOCK=1 开，缺省关）：开时候选行 6–11 格带
    /// <see cref="TurnClock"/> 曲线，关时这六格恒零、观测字节与没有这特征时逐位一致。进程级可写：
    /// proof 翻它钉两条口径（关=逐位不变、开=格值对目录）。配对约束（设计第 4 节）：旗标开只与带曲线
    /// 训练的新模型配对，冻结旧模型与历史复现一律旗标关。</summary>
    public static bool OppClock { get; set; } =
        string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_OPP_CLOCK"), "1", StringComparison.Ordinal);

    /// <summary>对手时钟目录的占比格（0–1 的双精度）编成万分比整数（0–10000），观测的占比格同口径。</summary>
    private static int ShareInTenThousandths(JsonElement row, string cell) =>
        Math.Clamp((int)Math.Round(row.GetProperty(cell).GetDouble() * 10000), 0, 10000);

    // 绑定跟随座位对象的寿命。搜索克隆只显式继承发起方，不能从对手克隆的 DeckCards 读出真牌表。
    private sealed class StartingList
    {
        internal readonly Dictionary<string, int> Counts;
        internal readonly short[] Profile;
        internal readonly (int Card, int Copies)[] Rows;

        internal StartingList(IEnumerable<string> ids)
        {
            string[] cards = ids.ToArray();
            Counts = cards.GroupBy(id => id, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            Profile = Archetypes.Profile(cards);
            Rows = Counts.Select(pair => (Card: CardIndex.Of(pair.Key), Copies: pair.Value))
                .OrderBy(row => row.Card).ToArray();
        }
    }

    private static readonly ConditionalWeakTable<Controller, StartingList> Original = new();

    /// <summary>只在模拟开局或记录提供真实牌表时登记该座位的原始牌表。</summary>
    internal static void BindOriginalDeck(Controller player, IEnumerable<string> ids) =>
        Original.Add(player, new StartingList(ids));

    /// <summary>搜索只给发起搜索的座位复制绑定，抽样对手从其模拟世界构造画像。</summary>
    internal static void CopyOriginalDeck(Controller source, Controller copy)
    {
        if (source.PlayerId != copy.PlayerId) throw new ArgumentException("deck identity must stay on the same seat");
        if (Original.TryGetValue(source, out var list)) Original.Add(copy, list);
    }

    internal static ReadOnlySpan<(int Card, int Copies)> OriginalRows(Controller player) =>
        Original.TryGetValue(player, out var list) ? list.Rows : ReadOnlySpan<(int, int)>.Empty;

    // 奥秘区枚举还包括公开的任务和任务线，只屏蔽普通暗置槽。
    private static IEnumerable<(int SourceId, string Card)> PublicPlays(Controller player, bool openingOnly = false)
    {
        var hidden = HiddenZoneRules.InstallableSecretSlots(player.SecretZone);
        foreach (var play in player.PlayHistory)
            if (play.SourceCard != null && (!openingOnly || !play.GeneratedAtPlay)
                && (hidden.Count == 0 || !hidden.Any(secret => secret.Id == play.SourceId)))
                yield return (play.SourceId, play.SourceCard.Id);
    }

    /// <summary>按实体去重公开证据，观测保留生成牌，抽样器只扣起始牌表中的牌。</summary>
    internal static List<string> PublicIds(Controller player, HashSet<int> seen = null, bool openingOnly = false)
    {
        seen ??= new HashSet<int>();
        var ids = new List<string>();
        foreach (var (sourceId, card) in PublicPlays(player, openingOnly))
            if (seen.Add(sourceId)) ids.Add(card);
        foreach (var dead in player.GraveyardZone)
            if ((!openingOnly || HiddenZoneRules.ProvenanceOf(dead).IsOpening) && seen.Add(dead.Id)) ids.Add(dead.Card.Id);
        return ids;
    }

    /// <summary>观测的实时区域计数来源，缺少原始牌表时也用己方可见段估算画像。</summary>
    public static List<(int Zone, string Id, bool Mine)> ObservableIds(Controller player)
    {
        var observable = new List<(int Zone, string Id, bool Mine)>(128);
        Game game = player.Game;
        foreach (IPlayable held in player.DeckZone) observable.Add((Observation.ZoneMyDeck, held.Card.Id, true));
        foreach (IPlayable dead in player.GraveyardZone) observable.Add((Observation.ZoneMyGraveyard, dead.Card.Id, dead.Controller == player));
        foreach (IPlayable dead in player.Opponent.GraveyardZone) observable.Add((Observation.ZoneTheirGraveyard, dead.Card.Id, dead.Controller == player));
        foreach (int id in player.DiscardedEntities)
            observable.Add((Observation.ZoneMyDiscarded, game.IdEntityDic.TryGetValue(id, out IPlayable discarded) ? discarded.Card.Id : null, true));
        foreach (var entry in player.PlayHistory) observable.Add((Observation.ZoneMyPlayed, entry.SourceCard?.Id, true));
        foreach (var play in PublicPlays(player.Opponent))
            observable.Add((Observation.ZoneTheirPlayed, play.Card, false));
        foreach (var secret in player.SecretZone) observable.Add((Observation.ZoneMySecrets, secret.Card.Id, true));
        return observable;
    }

    private static IEnumerable<string> VisibleOwnCards(Controller player)
    {
        foreach (var (_, id, mine) in ObservableIds(player))
            if (mine && id != null) yield return id;
        foreach (var card in player.HandZone) yield return card.Card.Id;
    }

    /// <summary>有开局牌表时画像固定，缺失时从玩家可见的己方牌估算。</summary>
    public static short[] ProfileOf(Controller player) => Original.TryGetValue(player, out var list)
        ? (short[])list.Profile.Clone() : Profile(VisibleOwnCards(player));

    /// <summary>按原始牌表精确匹配版本，只有缺少原始牌表时才用可见牌所覆盖的最大版本估算。</summary>
    public static (int Index, int Size, int MaxCopies) OwnDeck(Controller player)
    {
        bool exact = Original.TryGetValue(player, out var list);
        var counts = exact ? list.Counts : VisibleOwnCards(player).GroupBy(id => id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        int size = counts.Values.Sum();
        VersionList best = null;
        foreach (VersionList version in _versions)
        {
            if (exact && version.Size != size) continue;
            bool covered = true;
            foreach (var pair in version.Counts)
                if (counts.GetValueOrDefault(pair.Key) < pair.Value) { covered = false; break; }
            if (covered && (best == null || version.Size > best.Size)) best = version;
        }
        if (best != null) return (best.ArchIndex, best.Size, best.MaxCopies);
        return (-1, size, counts.Count == 0 ? 0 : counts.Values.Max());
    }

    /// <summary>随从和法术的费用档（画像的七档）：0–1、2、3、4、5、6、7 以上。</summary>
    private static int CostTier(int cost) => cost <= 1 ? 0 : Math.Min(cost - 1, 6);

    /// <summary>
    /// 一副牌表的卡组画像：52 个数（49 个数 + 尾部 3 个 0，全部数值取自引擎的卡表）。次序钉死：
    /// 0 牌数，1 单卡最多几张；2–7 随从、法术、武器、场所、英雄牌、其他各几张；8–14 随从按费用 0–1/2/3/4/5/6/7+
    /// 各几张；15–21 法术同样七档；22 传说几张；23–35 带亡语、战吼、发现、奥秘、嘲讽、圣盾、吸血、突袭、冲锋、
    /// 风怒、剧毒、复生、冻结的牌各几张；36–46 野兽、恶魔、龙、海盗、鱼人、元素、机械、亡灵、纳迦、图腾、野猪人
    /// 各几张；47 非中立，48 中立。卡表里没有的 ID 跳过。
    /// </summary>
    public static short[] Profile(IEnumerable<string> cardIds)
    {
        var numbers = new int[Observation.ProfileLen];
        int maxCopies = 0;
        foreach (var group in cardIds.Where(id => id != null).GroupBy(id => id, StringComparer.Ordinal))
        {
            Card card = Cards.FromId(group.Key);
            if (card == null) continue;
            int copies = group.Count();
            if (copies > maxCopies) maxCopies = copies;
            numbers[0] += copies;
            numbers[card.Type switch
            {
                CardType.MINION => 2,
                CardType.SPELL => 3,
                CardType.WEAPON => 4,
                CardType.LOCATION => 5,
                CardType.HERO => 6,
                _ => 7,
            }] += copies;
            if (card.Type == CardType.MINION) numbers[8 + CostTier(card.Cost)] += copies;
            if (card.Type == CardType.SPELL) numbers[15 + CostTier(card.Cost)] += copies;
            if (card.Rarity == Rarity.LEGENDARY) numbers[22] += copies;
            if (card.Deathrattle) numbers[23] += copies;                       // 亡语
            if (card[GameTag.BATTLECRY] == 1) numbers[24] += copies;           // 战吼
            if (card[GameTag.DISCOVER] == 1) numbers[25] += copies;            // 发现
            if (card.IsSecret) numbers[26] += copies;                          // 奥秘
            if (card.Taunt) numbers[27] += copies;                             // 嘲讽
            if (card.DivineShield) numbers[28] += copies;                      // 圣盾
            if (card.LifeSteal) numbers[29] += copies;                         // 吸血
            if (card.Rush) numbers[30] += copies;                              // 突袭
            if (card.Charge) numbers[31] += copies;                            // 冲锋
            if (card.Windfury) numbers[32] += copies;                          // 风怒
            if (card.Poisonous) numbers[33] += copies;                         // 剧毒
            if (card[GameTag.REBORN] == 1) numbers[34] += copies;              // 复生
            if (card[GameTag.FREEZE] == 1) numbers[35] += copies;              // 冻结
            if (card.IsRace(Race.BEAST)) numbers[36] += copies;                // 野兽
            if (card.IsRace(Race.DEMON)) numbers[37] += copies;                // 恶魔
            if (card.IsRace(Race.DRAGON)) numbers[38] += copies;               // 龙
            if (card.IsRace(Race.PIRATE)) numbers[39] += copies;               // 海盗
            if (card.IsRace(Race.MURLOC)) numbers[40] += copies;               // 鱼人
            if (card.IsRace(Race.ELEMENTAL)) numbers[41] += copies;            // 元素
            if (card.IsRace(Race.MECHANICAL)) numbers[42] += copies;           // 机械
            if (card.IsRace(Race.UNDEAD)) numbers[43] += copies;               // 亡灵
            if (card.IsRace(Race.NAGA)) numbers[44] += copies;                 // 纳迦
            if (card.IsRace(Race.TOTEM)) numbers[45] += copies;                // 图腾
            if (card.IsRace(Race.QUILBOAR)) numbers[46] += copies;             // 野猪人
            numbers[card.Class == CardClass.NEUTRAL ? 48 : 47] += copies;      // 中立 / 非中立（多职业算非中立）
        }
        numbers[1] = maxCopies;
        var profile = new short[Observation.ProfileLen];
        for (int i = 0; i < Observation.ProfileLen; i++) profile[i] = (short)Math.Clamp(numbers[i], 0, short.MaxValue);
        return profile;
    }

    /// <summary>表外牌的似然（ε）：真卡组和主牌表差几张，发现、随机、借来的牌也会进对方的墓地，见到一张并集里有、
    /// 这套表里没有的牌不至于把这套枪毙，只打折（贝叶斯方案定的量级，小 ε）。</summary>
    public const double OffListLikelihood = 0.01;

    /// <summary>先验的平滑底：占比是万分比的整数，0 占比的原型（概率 0）在 log 里直接死掉；给它这么一点概率。</summary>
    public const double PriorFloor = 0.0005;

    /// <summary>
    /// 候选原型的后验分布（贝叶斯在线更新，归一化）：先验是占比（平滑过），
    /// 每张公开的牌打一次分——在表里按平滑包含概率（近似：主牌表按去重的卡牌 ID 记，没有张数，一张牌就是 1/N），
    /// 在并集但不在表里按 <see cref="OffListLikelihood"/>；并集外的牌（衍生牌、别的职业的牌）不打分。
    /// 全部在对数域里算（连乘下溢），softmax 归一化。还没公开的牌不罚——没出不是没有。
    /// <para>publicIds 是空（换牌、什么都还没公开）时后验就是归一化的先验。来源权重（发现/借来的牌降权 0.2～0.5）、
    /// 超张数惩罚、费用可行性这些要事件的来源标记，编码里还没有，近似为 1，等真实对局的样本说明了再加。</para>
    /// <para>分层在这里是现成的：候选本来就是职业底下的原型；具体版本牌表的 Top-K 是搜索抽样（设计第 8 节）要时再算。</para>
    /// </summary>
    /// <param name="candidates">一个职业的全部原型（<see cref="ForClass"/>）。</param>
    /// <param name="publicIds">对方公开的牌（打过的牌和墓地），实体一级、带重复；null 或空按还没公开算。</param>
    public static double[] Belief(IReadOnlyList<Entry> candidates, IReadOnlyList<string> publicIds)
    {
        var posterior = new double[candidates.Count];
        if (candidates.Count == 0) return posterior;
        double priorSum = 0;
        for (int i = 0; i < candidates.Count; i++) priorSum += candidates[i].Share;
        double floorSum = PriorFloor * candidates.Count;
        var scores = new double[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
            scores[i] = Math.Log((candidates[i].Share + PriorFloor) / (priorSum + floorSum));
        if (publicIds != null && publicIds.Count != 0)
        {
            var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds), StringComparer.Ordinal);
            foreach (string id in publicIds)
            {
                if (id == null || !union.Contains(id)) continue;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Entry entry = candidates[i];
                    double p = entry.Contains(id)
                        ? 1.0 / entry.CardIds.Count
                        : OffListLikelihood;
                    scores[i] += Math.Log(p);
                }
            }
        }
        double top = scores.Max();
        double sum = 0;
        for (int i = 0; i < candidates.Count; i++) sum += posterior[i] = Math.Exp(scores[i] - top);
        for (int i = 0; i < candidates.Count; i++) posterior[i] /= sum;
        return posterior;
    }
}
