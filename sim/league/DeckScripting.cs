using System.Runtime.CompilerServices;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace LeagueSim;

/// <summary>
/// 开演前把牌库摆成记录说的样子。DeckZone 下标 0 是牌库底，最后一个下标是顶（TopCard）；
/// 抽牌抽的是顶。已知卡牌 ID 在该玩家的牌库里找一张（同一张不能被两处占用），找不到就把一张填充卡
/// 整个换成那张牌（日志只揭晓过揭过的牌，真实牌表不可知：没揭过的都是填充卡，牌库张数保持不变）；
/// 填充卡用尽时把「最少用」的一张真牌原位换成那张牌（置换兜底，清单是下界、洗回的循环记录后期才揭示）。
/// 摆放有几条路，同一列内互不干扰：
///   底段·交换（deck_bottom，打出 TSC_908 那一步）：列表头是这一段的最上面，列表尾落在下标 0。
///   按下标从小到大逐张放进下标 m-k（第 k 张从底数），先放底下的，后放的插在更高下标，不扰动已放好的。
///   底段·挑选（deck_bottom，打出 WW_092 那一步）：列表是选择提供出来的次序，第一张在最底下（下标 0），
///   见 ScriptBottomOffers。
///   顶部清单（draws 无第三项）：第 i 次抽牌要拿到第 i 项，按下标从大到小放，第 i 项落在从顶数第 i 张。
/// 两处都先全部 Remove 再插回。注意引擎的 DeckZone.Add 对回插的牌会重开 DECK 触发器
/// （TriggerActivation.DECK）、重置 PREPARED 的费用并重查奇偶费用（炉底燃料这类“牌库里就有触发器”
/// 的卡因此不受搬动影响）——这是搬牌的副作用，Vanilla 填充卡无触发器，不受影响。
/// </summary>
public static class DeckScripting
{
    private static readonly string[] FillerCandidates = { "CS2_200", "CS2_186" };

    /// <summary>无部落无文本的 Vanilla 随从当填充卡：没揭过的牌本来就该是“普通的一张”。
    /// 有指向战吼的混进来会在重演里偷偷打 3 点（清单里的火元素混进过一回）：
    /// 条件里再加上“没有文本、没有 PowerTask”，清单自己守自己的约定。</summary>
    public static Card FillerCard()
    {
        foreach (string id in FillerCandidates)
        {
            Card card = Cards.FromId(id);
            if (card != null && card.Implemented && card.Type == CardType.MINION
                && card.Text == null && card.Power?.PowerTask == null) return card;
        }
        throw new InvalidOperationException("no vanilla filler card available (tried " + string.Join(", ", FillerCandidates) + ")");
    }

    // 记录对每一方点名的牌库事件数（换牌补抽、抽牌、牌库底段、牌库离开；硬币和引擎没有的卡不算）：
    // 置换兜底用它挑「最少用」的替身——同名张数超出记录点名次数的才是花不完的富余，动它一张，
    // 后面点到名的步还有得用。按记录缓存（记录是每次重演一个实例，逐步摆牌不用重算）。
    private static readonly ConditionalWeakTable<ReplayRecord, Dictionary<int, IReadOnlyDictionary<string, int>>> DemandCache = new();

    internal static IReadOnlyDictionary<string, int> DemandProfile(ReplayRecord record, int player)
    {
        var perRecord = DemandCache.GetOrCreateValue(record);
        if (perRecord.TryGetValue(player, out var cached)) return cached;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        void Count(string id)
        {
            if (id == null || ReplayCapture.IsCoin(id) || ReplayCapture.CardOf(id) == null) return;
            counts.TryGetValue(id, out int count);
            counts[id] = count + 1;
        }
        var mull = record.MulliganOf(player);
        if (mull != null)
            foreach (var draw in mull.Draws ?? new List<DrawEntry>())
                if (draw.Player == player) Count(draw.Card);
        foreach (var step in record.Steps ?? new List<StepInfo>())
        {
            foreach (var draw in step.DrawsOf(player)) Count(draw.Card);
            foreach (string id in step.DeckBottomOf(player) ?? new List<string>()) Count(id);
            foreach (string id in step.DeckOutOf(player) ?? new List<string>()) Count(id);
        }
        perRecord[player] = counts;
        return counts;
    }

    /// <summary>
    /// 开记录前建一副牌库：列表第一张洗牌关闭时最顶上（Game 构造会 Reverse 后入区）。开局发到的牌挨个占一个位置：
    /// 日志没揭晓的（null）、引擎没有的卡都用填充卡占着，发到手上的张数、次序才和记录一样；幸运币不是从牌库发的，跳过。
    /// </summary>
    public static List<Card> OpeningDeck(List<string> opening, Card filler)
    {
        var cards = new List<Card>();
        foreach (string id in opening)
        {
            if (ReplayCapture.IsCoin(id)) continue;
            cards.Add(ReplayCapture.CardOf(id) ?? filler);
        }
        while (cards.Count < DeckZone.StartingCards) cards.Add(filler);
        return cards;
    }

    /// <summary>
    /// 把已知卡牌按顺序摆到牌库顶：第 i 项（null 占位跳过）落成从顶数第 i 张。reserved 里的实体
    /// 是别的清单已占用的，不许再动。从浅到深逐张放（先放最上面的）：每张先摘出来再插到
    /// 下标 count-i，摘牌把已放好的那几张整体下移一位，插牌又把它们顶回去，深度不变；
    /// 反过来先深后浅时，摘牌的下移没人顶回去，深处的卡就错了位。
    /// </summary>
    public static string ScriptTop(Game game, Controller player, IReadOnlyList<string> ids, HashSet<int> reserved,
        IReadOnlyDictionary<string, int> demands = null, List<string> notes = null)
    {
        var deck = player.DeckZone;
        for (int i = 1; i <= ids.Count; i++)
        {
            string id = ids[i - 1];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, deck.Count - i, reserved, demands, notes);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 摆牌库底段：segment[0] 放这一段最上面（下标 m-1），segment[m-1] 落在下标 0。null 占位不动，
    /// 谁落在那个位置都行（日志没揭晓那张）。
    /// </summary>
    public static string ScriptBottom(Game game, Controller player, IReadOnlyList<string> segment, HashSet<int> reserved,
        IReadOnlyDictionary<string, int> demands = null, List<string> notes = null)
    {
        var deck = player.DeckZone;
        int m = segment.Count;
        for (int k = m; k >= 1; k--)
        {
            string id = segment[k - 1];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, m - k, reserved, demands, notes);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 摆挑选那一步（打出 WW_092）的牌库底段。记录里是选择提供出来的次序；引擎的选项是
    /// DeckZone.Take(3)，从下标 0（最底下）往上逐张取，结算也按这个次序。所以 segment[0] 放在下标 0，
    /// 往后依次往上（下标 k），引擎开出来的选项次序才等于记录里的次序。和交换那一步的方向正相反。
    /// </summary>
    public static string ScriptBottomOffers(Game game, Controller player, IReadOnlyList<string> segment, HashSet<int> reserved,
        IReadOnlyDictionary<string, int> demands = null, List<string> notes = null)
    {
        var deck = player.DeckZone;
        for (int k = 0; k < segment.Count; k++)
        {
            string id = segment[k];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, k, reserved, demands, notes);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 把挑选那一步（打出 WW_092）摆在牌库底的选项重新认出来、占住。回答那一步另起一份 reserved，
    /// 不占的话顶部清单里一张同名的牌会把底段的选项挪到顶上（有一局选项 [WW_441, UNG_830, MIS_027]，
    /// 炉底燃料抽上来的是另一张 UNG_830）：它先被抽进手，轮到它时已经不在牌库，底段少销毁一张，牌库张数多 1。
    /// 占住之后顶部清单里的同名牌另换一张填充卡。
    /// </summary>
    public static void ReserveBottom(Controller player, IReadOnlyList<string> segment, HashSet<int> reserved)
    {
        var deck = player.DeckZone;
        for (int k = 0; k < segment.Count; k++)
        {
            IPlayable card = segment[k] == null ? null : FindUnreserved(deck, segment[k], reserved);
            if (card != null) reserved.Add(card.Id);
        }
    }

    // 把 ID 对应的牌挪到给定下标：先从牌库摘出来（不占别人的位），再插回去。占用的实体记进
    // reserved，同一列里（比如底段和顶部清单）不许重复动一张。找不到同名的牌时先换填充卡；
    // 填充卡用尽就置换兜底——把最少用的一张真牌原位换成点名的牌。
    private static string PlaceCard(Game game, Controller player, DeckZone deck, string id, int index, HashSet<int> reserved,
        IReadOnlyDictionary<string, int> demands = null, List<string> notes = null)
    {
        if (index < 0 || index > deck.Count)
            return $"cannot script: deck index {index} out of range ({deck.Count} cards) for {id}";
        IPlayable card = FindUnreserved(deck, id, reserved);
        if (card == null)
        {
            // 引擎没有这张卡：什么都不摆，那一深留着原来的牌。抽到它时状态会对不上，那一步的报告里看得见。
            if (ReplayCapture.CardOf(id) == null) return null;
            IPlayable filler = TakeFiller(deck, reserved);
            if (filler != null)
            {
                // 填充卡换实体：整张拿走，新的补上（张数不变）；入区走引擎自己的正路
                // （InsertIntoDeck 走 DeckZone.Add，重开 DECK 触发器）。
                deck.Remove(filler);
                var created = Entity.FromCard(player, ReplayCapture.CardOf(id));
                Generic.InsertIntoDeck(player, created, index);
                reserved.Add(created.Id);
                return null;
            }
            // 清单是下界、真实牌库装不下它的全部主张：记录后期还会揭示已经离开牌库的牌（洗回牌库的循环），
            // 那一步牌库里本来就该有它。填充卡没了，把最少用的一张真牌原位换成它——张数不变，换掉的那份
            // 记录后面点不到名就没有代价；真还要用，后面点到名时照样种得回来。整张换不出（满库真牌都是
            // 记录要点名的）才响亮地报。
            IPlayable victim = EvictFor(deck, id, reserved, demands);
            if (victim == null) return $"no filler left in p{player.PlayerId}'s deck for {id}";
            // 跨类型替换会保留实体号并更换对象。后续移位必须使用当前区域里的新对象。
            string replaced = victim.Card.Id;
            victim = Generic.ChangeEntityBlock(player, victim, ReplayCapture.CardOf(id), true);
            deck.Remove(victim);
            Generic.InsertIntoDeck(player, victim, index);
            reserved.Add(victim.Id);
            notes?.Add($"{id} is planted over {replaced} (p{player.PlayerId}'s deck has no filler card left; the"
                + " known deck list is a lower bound, so a re-reveal of a card that already left is served by re-labelling"
                + " the least-needed deck member)");
            return null;
        }
        deck.Remove(card);
        deck.Add(card, index);
        reserved.Add(card.Id);
        return null;
    }

    // 置换兜底的人选：同名（未占用）张数减去记录点名的次数，富余最大的先换——动它一张，后面点到名的步
    // 还有得用。开局发到的真牌排在后（记录里真发过、别的机制还可能读它）；同分取更深处的（离抽牌远）。
    // demands 缺着（换牌阶段的摆放没有记录上下文）就只按开局出身和深度挑。
    private static IPlayable EvictFor(DeckZone deck, string id, HashSet<int> reserved,
        IReadOnlyDictionary<string, int> demands)
    {
        IPlayable victim = null;
        int best = int.MinValue;
        foreach (IPlayable held in deck)
        {
            if (reserved.Contains(held.Id)) continue;
            string heldId = held.Card.Id;
            if (heldId == FillerCard().Id) continue;
            int copies = 0;
            foreach (IPlayable other in deck)
                if (!reserved.Contains(other.Id) && ReplayCapture.SameCard(other.Card.Id, heldId)) copies++;
            int need = 0;
            if (demands != null)
                foreach (var kv in demands)
                    if (ReplayCapture.SameCard(kv.Key, heldId)) { need = kv.Value; break; }
            int score = copies - need;
            if (HiddenZoneRules.ProvenanceOf(held).IsOpening) score -= 2;
            if (score > best) { best = score; victim = held; }
        }
        return victim;
    }

    private static IPlayable FindUnreserved(DeckZone deck, string id, HashSet<int> reserved)
    {
        foreach (IPlayable card in deck)
            if (ReplayCapture.SameCard(card.Card.Id, id) && !reserved.Contains(card.Id)) return card;
        return null;
    }

    private static IPlayable TakeFiller(DeckZone deck, HashSet<int> reserved)
    {
        string fillerId = FillerCard().Id;
        foreach (IPlayable card in deck)
            if (card.Card.Id == fillerId && !reserved.Contains(card.Id)) return card;
        return null;
    }

    /// <summary>
    /// 把 pick 点名的卡补种进牌库（从牌库里发现一类效果的选项取自牌库内容，记录里没有牌表，
    /// 但 pick 证明那张卡本来就在写记录那方的牌库里）：牌库里已经有这张就什么都不做，没有就换掉一张
    /// 填充卡，张数不变。它随后被选择的效果按实体抽走，放哪个深度都一样。copies 是牌库里至少要有几张。
    /// 牌库里没有填充卡可换、或者引擎没有这张卡时补不了，返回 false。
    /// </summary>
    public static bool Plant(Game game, int playerNumber, string cardId, int copies = 1)
    {
        var player = playerNumber == 1 ? game.Player1 : game.Player2;
        var deck = player.DeckZone;
        Card card = ReplayCapture.CardOf(cardId);
        if (card == null) return false;
        int have = deck.Count(entry => ReplayCapture.SameCard(entry.Card.Id, cardId));
        for (int i = have; i < copies; i++)
        {
            var filler = TakeFiller(deck, new HashSet<int>());
            if (filler == null) return false;
            deck.Remove(filler);
            var created = Entity.FromCard(player, card);
            Generic.InsertIntoDeck(player, created, 0);
        }
        return true;
    }

    /// <summary>这张牌是不是填充卡（没揭晓过的牌在重演的牌库、手牌里都是它）。</summary>
    public static bool IsFillerId(string id) => id == FillerCard().Id;

    /// <summary>按顺序把一批牌种到牌库底（一张换一张填充卡，张数不动）：重演的补种用。引擎没有的卡整个不做。
    /// 填充卡用尽时走置换兜底（EvictFor），换了也换不出才返回 false。</summary>
    public static bool PlantBottom(Game game, int playerNumber, IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, int> demands = null, List<string> notes = null)
    {
        var player = playerNumber == 1 ? game.Player1 : game.Player2;
        var deck = player.DeckZone;
        // 同一批离开牌库的同名牌各占一个实体，已排好的牌也不能再被置换兜底选中。
        var reserved = new HashSet<int>();
        foreach (string id in ids)
        {
            Card card = ReplayCapture.CardOf(id);
            if (card == null) return false;
            // 牌库里已经有一张没被占用的同名副本就复用它（挪到牌库底），不补种第二张：Plant() 有同样的卫生检查，
            // 这里漏了——回牌库再挑走的牌每补种一次吃一张占位卡，还把牌库搞出记录里没有的多余同名牌
            // （有一次对局 seed 104：TTN_463 两次「从牌库中间挑走」，占位卡耗尽，真正藏在底下的 END_016 没得摆）。
            var existing = FindUnreserved(deck, id, reserved);
            if (existing != null)
            {
                deck.Remove(existing);
                Generic.InsertIntoDeck(player, existing, 0);
                reserved.Add(existing.Id);
                continue;
            }
            IPlayable filler = TakeFiller(deck, reserved);
            if (filler != null)
            {
                deck.Remove(filler);
                var created = Entity.FromCard(player, card);
                Generic.InsertIntoDeck(player, created, 0);
                reserved.Add(created.Id);
                continue;
            }
            IPlayable victim = EvictFor(deck, id, reserved, demands);
            if (victim == null) return false;
            string replaced = victim.Card.Id;
            victim = Generic.ChangeEntityBlock(player, victim, card, true);
            deck.Remove(victim);
            Generic.InsertIntoDeck(player, victim, 0);
            reserved.Add(victim.Id);
            notes?.Add($"{id} is planted over {replaced} (p{playerNumber}'s deck has no filler card left; the known"
                + " deck list is a lower bound, so a re-reveal of a card that already left is served by re-labelling the"
                + " least-needed deck member)");
        }
        return true;
    }

    /// <summary>
    /// 把牌库凑到 size 张：多出来的补填充卡，少的从底下拿走填充卡。只动填充卡（已知的牌都是记录点名的），
    /// 补的和拿的都在底下，不碰顶上等着抽的。填充卡不够拿时返回 false。
    /// </summary>
    public static bool Resize(Game game, Controller player, int size)
    {
        var deck = player.DeckZone;
        string fillerId = FillerCard().Id;
        while (deck.Count < size)
        {
            var created = Entity.FromCard(player, FillerCard());
            Generic.InsertIntoDeck(player, created, 0);
        }
        for (int i = deck.Count - 1; i >= 0 && deck.Count > size; i--)
        {
            var card = deck[i];
            if (card.Card.Id != fillerId) continue;
            deck.Remove(card);
            player.SetasideZone.Add(card);
        }
        return deck.Count == size;
    }
}
