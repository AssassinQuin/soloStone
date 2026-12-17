using System.Text.Json;
using SabberStoneCore.Enums;

namespace LeagueSim;

/// <summary>
/// 环境统计文件（data/league/wild-meta-2026-12.json）里的原型表：名字、职业、该职业里的占比（万分比的整数）、
/// 主牌表（去重的卡牌 ID）。次序 = 文件里 archetypes 的次序：它同时是候选卡组三行的排法、deck 张量的取值、
/// 样本文件头原型词表的次序（价值网络 V2 修订第 1、3 节）。
/// <para>模拟器启动时装载（Program.Main）；没装载（比如 proof 里编一局没有原型的局）时 ForClass 给空，
/// 候选三行全空、deck 全是 -1。一个职业的原型多于 <see cref="MaxCandidates"/> 时装载即报错，不截断。
/// 装载要么整体成功要么不动旧表：装载失败后旧表照常用（proof 钉住这一点）。</para>
/// </summary>
public static class Archetypes
{
    public const int MaxCandidates = 3;

    public sealed class Entry
    {
        public string Name { get; }
        /// <summary>统计文件里的职业写法（「Warlock」）。</summary>
        public string Class { get; }
        /// <summary>这个原型在该职业里的占比，万分比的整数（0.4928 → 4928）。</summary>
        public int Share { get; }
        /// <summary>主牌表（统计文件的 card_ids），去重，文件里的次序。</summary>
        public IReadOnlyList<string> CardIds { get; }

        private readonly HashSet<string> _cardIdSet;

        public Entry(string name, string cardClass, int share, IReadOnlyList<string> cardIds)
        {
            Name = name;
            Class = cardClass;
            Share = share;
            CardIds = cardIds;
            _cardIdSet = new HashSet<string>(cardIds, StringComparer.Ordinal);
        }

        /// <summary>一张卡在不在这套主牌表里。</summary>
        public bool Contains(string cardId) => _cardIdSet.Contains(cardId);
    }

    private static IReadOnlyList<Entry> _table = Array.Empty<Entry>();
    private static Dictionary<string, IReadOnlyList<Entry>> _byClass = new(StringComparer.Ordinal);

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

    /// <summary>从环境统计文件装载原型表。一个职业的原型多于 MaxCandidates 时抛出，不装载。</summary>
    public static void Load(string metaPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(metaPath));
        var entries = new List<Entry>();
        var byClass = new Dictionary<string, List<Entry>>(StringComparer.Ordinal);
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
            var entry = new Entry(name, cardClass, share, cardIds);
            entries.Add(entry);
            string key = Normalize(cardClass);
            if (!byClass.TryGetValue(key, out var list)) byClass[key] = list = new List<Entry>();
            list.Add(entry);
        }
        foreach (var pair in byClass)
            if (pair.Value.Count > MaxCandidates)
                throw new InvalidOperationException(
                    $"the meta file has {pair.Value.Count} archetypes of {pair.Value[0].Class}, more than the {MaxCandidates} candidate rows");
        _table = entries.ToArray();
        _byClass = byClass.ToDictionary(pair => pair.Key, pair => pair.Value as IReadOnlyList<Entry>);
    }

    /// <summary>表外牌的似然（ε）：真卡组和主牌表差几张，发现、随机、借来的牌也会进对方的墓地，见到一张并集里有、
    /// 这套表里没有的牌不至于把这套枪毙，只打折。负责人 2026-12-17 的贝叶斯方案给的量级（小 ε）。</summary>
    public const double OffListLikelihood = 0.01;

    /// <summary>先验的平滑底：占比是万分比的整数，0 占比的原型（概率 0）在 log 里直接死掉；给它这么一点概率。</summary>
    public const double PriorFloor = 0.0005;

    /// <summary>
    /// 候选原型的后验分布（贝叶斯在线更新，归一化；负责人 2026-12-17 的方案）：先验是占比（平滑过），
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
