using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace LeagueSim;

/// <summary>
/// 开演前把牌库摆成记录说的样子。DeckZone 下标 0 是牌库底，最后一个下标是顶（TopCard）；
/// 抽牌抽的是顶。已知卡牌 ID 在该玩家的牌库里找一张（同一张不能被两处占用），找不到就把一张填充卡
/// 整个换成那张牌（日志只揭晓过揭过的牌，真实牌表不可知：没揭过的都是填充卡，牌库张数保持不变）。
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
    /// 有指向战吼的混进来会在重演里偷偷打 3 点（2026-12-14 清单里的火元素，见追踪表问题清单）：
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
    public static string ScriptTop(Game game, Controller player, IReadOnlyList<string> ids, HashSet<int> reserved)
    {
        var deck = player.DeckZone;
        for (int i = 1; i <= ids.Count; i++)
        {
            string id = ids[i - 1];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, deck.Count - i, reserved);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 摆牌库底段：segment[0] 放这一段最上面（下标 m-1），segment[m-1] 落在下标 0。null 占位不动，
    /// 谁落在那个位置都行（日志没揭晓那张）。
    /// </summary>
    public static string ScriptBottom(Game game, Controller player, IReadOnlyList<string> segment, HashSet<int> reserved)
    {
        var deck = player.DeckZone;
        int m = segment.Count;
        for (int k = m; k >= 1; k--)
        {
            string id = segment[k - 1];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, m - k, reserved);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 摆挑选那一步（打出 WW_092）的牌库底段。记录里是选择提供出来的次序；引擎的选项是
    /// DeckZone.Take(3)，从下标 0（最底下）往上逐张取，结算也按这个次序。所以 segment[0] 放在下标 0，
    /// 往后依次往上（下标 k），引擎开出来的选项次序才等于记录里的次序。和交换那一步的方向正相反。
    /// </summary>
    public static string ScriptBottomOffers(Game game, Controller player, IReadOnlyList<string> segment, HashSet<int> reserved)
    {
        var deck = player.DeckZone;
        for (int k = 0; k < segment.Count; k++)
        {
            string id = segment[k];
            if (id == null || ReplayCapture.IsCoin(id)) continue;
            string error = PlaceCard(game, player, deck, id, k, reserved);
            if (error != null) return error;
        }
        return null;
    }

    /// <summary>
    /// 把挑选那一步（打出 WW_092）摆在牌库底的选项重新认出来、占住。回答那一步另起一份 reserved，
    /// 不占的话顶部清单里一张同名的牌会把底段的选项挪到顶上（2026-12-11 的一局：选项 [WW_441, UNG_830, MIS_027]，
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
    // reserved，同一列里（比如底段和顶部清单）不许重复动一张。
    private static string PlaceCard(Game game, Controller player, DeckZone deck, string id, int index, HashSet<int> reserved)
    {
        if (index < 0 || index > deck.Count)
            return $"cannot script: deck index {index} out of range ({deck.Count} cards) for {id}";
        IPlayable card = FindUnreserved(deck, id, reserved);
        if (card == null)
        {
            // 引擎没有这张卡：什么都不摆，那一深留着原来的牌。抽到它时状态会对不上，那一步的报告里看得见。
            if (ReplayCapture.CardOf(id) == null) return null;
            card = TakeFiller(deck, reserved);
            if (card == null) return $"no filler left in p{player.PlayerId}'s deck for {id}";
            // 填充卡换实体：整张拿走，新的补上（张数不变）；入区走引擎自己的正路
            // （InsertIntoDeck 走 DeckZone.Add，重开 DECK 触发器）。
            deck.Remove(card);
            var created = Entity.FromCard(player, ReplayCapture.CardOf(id));
            Generic.InsertIntoDeck(player, created, index);
            reserved.Add(created.Id);
            return null;
        }
        deck.Remove(card);
        deck.Add(card, index);
        reserved.Add(card.Id);
        return null;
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

    /// <summary>按顺序把一批牌种到牌库底（一张换一张填充卡，张数不动）：重演的补种用。引擎没有的卡整个不做。</summary>
    public static bool PlantBottom(Game game, int playerNumber, IReadOnlyList<string> ids)
    {
        var player = playerNumber == 1 ? game.Player1 : game.Player2;
        var deck = player.DeckZone;
        foreach (string id in ids)
        {
            Card card = ReplayCapture.CardOf(id);
            if (card == null) return false;
            // 牌库里已经有一张没被占用的同名副本就复用它（挪到牌库底），不补种第二张：Plant() 有同样的卫生检查，
            // 这里漏了——回牌库再挑走的牌每补种一次吃一张占位卡，还把牌库搞出记录里没有的多余同名牌
            // （2026-12-16，seed 104：TTN_463 两次「从牌库中间挑走」，占位卡耗尽，真正藏在底下的 END_016 没得摆）。
            var existing = deck.FirstOrDefault(entry => ReplayCapture.SameCard(entry.Card.Id, id));
            if (existing != null)
            {
                deck.Remove(existing);
                Generic.InsertIntoDeck(player, existing, 0);
                continue;
            }
            var filler = TakeFiller(deck, new HashSet<int>());
            if (filler == null) return false;
            deck.Remove(filler);
            var created = Entity.FromCard(player, card);
            Generic.InsertIntoDeck(player, created, 0);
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
