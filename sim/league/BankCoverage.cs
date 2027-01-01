// 题库固定预算搜索的输入审计。只读取评估器实际接收的可见行，不从模拟世界反查对手暗牌。
using System.Security.Cryptography;
using System.Text.Json;

namespace LeagueSim;

internal sealed class BankCoverage(IEvaluator inner, HashSet<string> seen) : IEvaluator
{
    internal sealed class Counts
    {
        public int Inputs { get; set; }
        public int UnseenInputs { get; set; }
        public int UnindexedRows { get; set; }
        public HashSet<string> UnindexedIds { get; } = new();
        public Dictionary<string, int> ByCard { get; } = new();
        public Dictionary<string, Dictionary<string, int>> ByField { get; } = new();
    }

    private readonly Counts _root = new(), _leaves = new();
    private string _error;
    internal object Report => new { Root = _root, Leaves = _leaves };

    internal static HashSet<string> Load(string path, string model)
    {
        using var file = File.OpenRead(model);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != "solostone-exposure/1"
            || root.GetProperty("onnx_sha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(file)))
            throw new InvalidDataException("coverage was not generated for this ONNX model");
        return root.GetProperty("seen_ids").EnumerateArray().Select(x => x.GetString()).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>严格牌池先单独评根，后续批只含叶子，缓存命中的输入也按实际请求计数。</summary>
    public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
    {
        var results = inner.Evaluate(batch);
        for (int i = 0; i < batch.Count; i++)
        {
            Counts counters = _root.Inputs == 0 ? _root : _leaves;
            var input = batch[i];
            counters.Inputs++;
            counters.UnindexedRows += input.UnindexedCards;
            counters.UnindexedIds.UnionWith(input.UnindexedIds);
            var missing = new HashSet<string>();
            int occurrences = 0;
            void Read(int index, string field)
            {
                if (index < 0) return;
                string id = CardIndex.Ids[index];
                if (seen.Contains(id)) return;
                occurrences++;
                missing.Add(id);
                if (!counters.ByField.TryGetValue(field, out var cards)) counters.ByField[field] = cards = new();
                cards[id] = cards.GetValueOrDefault(id) + 1;
            }
            for (int row = 0; row < input.Rows; row++)
            {
                int kind = input.Kind(row);
                if (kind == Observation.KindCandidate && input.Deck[row] < 0) continue;
                bool original = kind == Observation.KindCount && input.Num[row * Observation.Width] == Observation.ZoneOriginalDeck;
                Read(input.Card[row], original ? "original_deck" : "state");
                Read(input.Card2[row], "state_secondary");
            }
            for (int row = 0; row < input.ActionCount; row++)
            {
                Read(input.ActionCard[row], "action");
                Read(input.ActionCard2[row], "action_secondary");
            }
            if (occurrences != results[i].Unseen) _error = $"coverage counts {occurrences} unseen rows, ONNX reports {results[i].Unseen}";
            if (missing.Count > 0) counters.UnseenInputs++;
            foreach (string id in missing) counters.ByCard[id] = counters.ByCard.GetValueOrDefault(id) + 1;
        }
        return results;
    }

    // 搜索会把评估器异常记为作废。统计不一致须在搜索外显式失败。
    internal void Validate()
    {
        if (_error != null) throw new InvalidDataException(_error);
    }

    /// <summary>底层会话由题库在所有题目结束后统一释放。</summary>
    public void Dispose() { }
}
