using System.Text;

namespace LeagueSim;

// 搜索抽世界的账本：WorldSampler.Sample 每抽一次世界的读数——三个暗区按来源分的槽数、公开证据扣了几张、
// 候选怎么淘汰的、池有多大。成功时（降级世界也算成功，Degraded 记降级）随世界交给 Search 记进 WorldRecord，
// 无解时随 WorldUnsolvableException 抛出。
// 挂钩点：Search.RunWave（记）、MctsPolicy 的世界读数、对局日志的 world 行（Sampling.LoggedPolicy）、
// --world-audit 的逐模拟行、Program 的汇总行、proof league-world-sampler。

/// <summary>一个暗区的槽按来源分的账：位置已知的、只有身份已知的（K，留真牌）、生成牌（T，从来路池重抽）、
/// 残差（R，兼容模式留真牌）、从版本牌表发的（U）。</summary>
public readonly record struct WorldZoneCount(int KnownPosition, int KnownIdentity, int Provenance, int Residual, int Deal)
{
    /// <summary>对手知道身份的槽（位置已知 + 只有身份）。</summary>
    public int Known => KnownPosition + KnownIdentity;

    /// <summary>对手不知道身份的槽（T + R + U）。</summary>
    public int Unknown => Provenance + Residual + Deal;

    /// <summary>五个数斜线分隔，次序同字段：位置/身份/来路/残差/发牌。</summary>
    public override string ToString() => $"{KnownPosition}/{KnownIdentity}/{Provenance}/{Residual}/{Deal}";
}

/// <summary>一次候选淘汰的原因。</summary>
public enum WorldDrop
{
    /// <summary>这个原型没有版本牌表。</summary>
    NoVersions = 1,
    /// <summary>这套版本牌表缺一张公开的牌（明细是卡牌 ID）。</summary>
    LacksPublicCard = 2,
    /// <summary>原型表里有这张公开的牌，可没有任何一套版本牌表带它：排除不生效（设计第 2 节「全被排除就不排除」），只是记一笔。</summary>
    PublicCardInNoVersion = 3,
    /// <summary>扣掉公开的牌之后池是空的。</summary>
    PoolEmpty = 4,
    /// <summary>池比要发的槽少（明细是「池&lt;槽」）。</summary>
    PoolShort = 5,
    /// <summary>池里的奥秘比奥秘槽少（含来路池不可用、要从牌表奥秘里有放回抽的那种；明细是「池&lt;槽」）。</summary>
    SecretsShort = 6,
}

/// <summary>一次候选淘汰：哪个原型、哪套版本（-1 是原型级）、原因、明细（卡牌 ID 或「池&lt;槽」，没有是 null）。</summary>
public readonly record struct WorldDropRecord(int ArchetypeIndex, int VersionIndex, WorldDrop Reason, string Detail)
{
    /// <summary>紧凑形式「原型:版本:原因(明细)」。</summary>
    public override string ToString() =>
        $"{ArchetypeIndex}:{VersionIndex}:{Reason}{(string.IsNullOrEmpty(Detail) ? "" : "(" + Detail + ")")}";
}

/// <summary>严格模式发不满对手暗区的结构化原因（公开证据和版本牌表对不上，或池太小）。</summary>
public enum WorldUnsolvableReason
{
    /// <summary>对手职业没有候选行，也没有真实牌表可退。</summary>
    NoCandidates = 1,
    /// <summary>抽到的候选行都没有版本牌表。</summary>
    NoVersions = 2,
    /// <summary>扣掉公开的牌后每套版本牌表都填不满要发的槽（含奥秘不够、池为空）。不再按无解抛出：池族的淘汰
    /// 降级到池最大的尽力版本，账本由 <see cref="WorldAccount.Degraded"/> 记。</summary>
    PoolTooSmall = 3,
}

/// <summary>一次抽世界的账。槽数按来源分（设计第 6 节的 K/T/R/U），公开扣减按实体去重后每张几张，
/// 淘汰记录按抽到的次序；版本牌表的张数守恒：VersionSize = Deducted + Unswappable + PoolSize。</summary>
public sealed class WorldAccount
{
    /// <summary>这一次是不是严格模式（不读真牌、发不满就无解）。</summary>
    public bool StrictPool { get; internal set; }

    /// <summary>奥秘区的槽账（只有普通奥秘数组，和装填端同一份）。</summary>
    public WorldZoneCount Secret { get; internal set; }

    /// <summary>手牌的槽账。</summary>
    public WorldZoneCount Hand { get; internal set; }

    /// <summary>牌库的槽账。</summary>
    public WorldZoneCount Deck { get; internal set; }

    /// <summary>公开证据里每张牌几张：打出的、墓地里的、身份标记在的暗牌，按实体去重（已知的牌只扣一次），按卡牌 ID 排序。</summary>
    public IReadOnlyList<(string Id, int Count)> PublicDeductions { get; internal set; } = Array.Empty<(string, int)>();

    /// <summary>候选淘汰的记录，按抽到的次序；没有淘汰是空表。</summary>
    public IReadOnlyList<WorldDropRecord> Drops { get; internal set; } = Array.Empty<WorldDropRecord>();

    /// <summary>抽中的原型（Archetypes 表的下标；无解时是最后试过的那个，没有候选是 -1）。</summary>
    public int ArchetypeIndex { get; internal set; } = -1;

    /// <summary>抽中的版本牌表下标（-1 = 没有版本：兼容模式退回了真实主牌表，严格模式下不会发生）。</summary>
    public int VersionIndex { get; internal set; } = -1;

    /// <summary>最后装进池的那套版本牌表一共几张（起始牌表大小）。</summary>
    public int VersionSize { get; internal set; }

    /// <summary>版本牌表里按公开证据扣掉的张数（每张牌至多扣到它在版本里的重数）。</summary>
    public int Deducted { get; internal set; }

    /// <summary>版本牌表里装载不了或换不动定义、不进池的张数。</summary>
    public int Unswappable { get; internal set; }

    /// <summary>扣完、滤完之后池里的牌数。</summary>
    public int PoolSize { get; internal set; }

    /// <summary>要从版本牌表发的槽数（U，三个区合计，严格模式用它核池够不够）。</summary>
    public int Demand => Secret.Deal + Hand.Deal + Deck.Deal;

    /// <summary>按来路重抽的实体数（T 里抽到的）。</summary>
    public int ProvenanceRedrawn { get; internal set; }

    /// <summary>来路池是对方自己的暗区（FromHand/FromDeck，严格模式不列）或过滤后空了、改按版本牌表有放回抽一张的 T 槽数
    /// （兼容模式的这些槽留真牌，不计）。有放回，所以不占池、不进 <see cref="Demand"/>。</summary>
    public int ProvenanceFallback { get; internal set; }

    /// <summary>所有候选版本都被淘汰后降级到了池最大的尽力版本（池族的淘汰不再无解；候选行为空、连一套版本牌表
    /// 都没有时仍抛 <see cref="WorldUnsolvableException"/>）。</summary>
    public bool Degraded { get; internal set; }

    /// <summary>降级槽：池不带放回发不满的 U 槽里、改按尽力版本牌表行有放回抽补上的槽数（奥秘槽从该版本的奥秘清单抽）。</summary>
    public int DegradedSlots { get; internal set; }

    /// <summary>无解的原因；有值就是这一次抛了 <see cref="WorldUnsolvableException"/>。</summary>
    public WorldUnsolvableReason? Failure { get; internal set; }

    /// <summary>公开证据一共几张、几种。</summary>
    public (int Cards, int Ids) PublicTotals => (PublicDeductions.Sum(row => row.Count), PublicDeductions.Count);

    /// <summary>
    /// 一行的紧凑形式：键=值空格分隔，槽账是五个数的斜线串（位置/身份/来路/残差/发牌）。
    /// 对局日志的 world 行、--world-audit 的逐模拟行和 proof 的失败消息都拼它。
    /// <paramref name="includeDrops"/> 为假时不带这一次的淘汰记录（调用方自己接整次搜索的汇总时用）。
    /// </summary>
    public string Summary(bool includeDrops = true)
    {
        (int cards, int ids) = PublicTotals;
        var text = new StringBuilder(160);
        text.Append($"S={Secret} H={Hand} D={Deck}")
            .Append($" pub={cards}/{ids}ids pool={PoolSize}/{VersionSize} ded={Deducted} unsw={Unswappable}")
            .Append($" arch={ArchetypeIndex} ver={VersionIndex} redraw={ProvenanceRedrawn} fallback={ProvenanceFallback}");
        if (Degraded) text.Append($" degraded={DegradedSlots}");
        if (includeDrops && Drops.Count != 0) text.Append(" drops=").Append(string.Join(";", Drops));
        if (Failure.HasValue) text.Append(" unsolvable=").Append(Failure.Value);
        return text.ToString();
    }

    /// <summary>一行紧凑形式（见 <see cref="Summary"/>）。</summary>
    public override string ToString() => Summary();
}

/// <summary>
/// 严格模式下无解、带着账本抛出：对手职业没有候选行（NoCandidates），或候选连一套版本牌表都没有（NoVersions）。
/// 池族的淘汰降级到池最大的尽力版本，不再走到这里。Search 作废这一次模拟并按原因计数；一个决定的每次模拟都无解时
/// 策略回退、整局记 SearchFallback 隔离，回退的原因里带这条账。基类保留 InvalidOperationException，
/// 原来按「public pool」消息认它的调用方照旧认得。
/// </summary>
public sealed class WorldUnsolvableException : InvalidOperationException
{
    /// <summary>哪一类无解。</summary>
    public WorldUnsolvableReason Reason { get; }

    /// <summary>这一次的账：槽数、公开扣减、每套版本牌表怎么淘汰的。</summary>
    public WorldAccount Account { get; }

    public WorldUnsolvableException(WorldUnsolvableReason reason, WorldAccount account)
        : base("public pool cannot fill the hidden slots: " + reason + " [" + (account?.Summary() ?? "no account") + "]")
    {
        Reason = reason;
        Account = account;
    }
}
