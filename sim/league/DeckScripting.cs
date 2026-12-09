using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace LeagueSim;

/// <summary>
/// 开演前把牌库摆成记录说的样子（E2）。DeckZone 下标 0 是牌库底，最后一个下标是顶（TopCard）；
/// 抽牌抽的是顶。已知卡牌 ID 在该玩家的牌库里找一张（同一张不能被两处占用），找不到就把一张填充卡
/// 整个换成那张牌（补充说明 1：日志只揭晓过揭过的牌，真实牌表不可知，牌库张数保持不变）。
/// 摆放有两条路，同一列内互不干扰：
///   底段（deck_bottom）：列表头是这一段的最上面，列表尾落在下标 0。按下标从小到大逐张放进
///   下标 m-k（第 k 张从底数），先放底下的，后放的插在更高下标，不扰动已放好的。
///   顶部清单（draws 无第三项）：第 i 次抽牌要拿到第 i 项，按下标从大到小放，第 i 项落在从顶数第 i 张。
/// 两处都先全部 Remove 再插回。注意引擎的 DeckZone.Add 对回插的牌会重开 DECK 触发器
/// （TriggerActivation.DECK）、重置 PREPARED 的费用并重查奇偶费用（炉底燃料这类“牌库里就有触发器”
/// 的卡因此不受搬动影响）——这是搬牌的副作用，Vanilla 填充卡无触发器，不受影响。
/// </summary>
public static class DeckScripting
{
    private static readonly string[] FillerCandidates = { "CS2_200", "CS2_042", "CS2_186" };

    /// <summary>无部落无文本的 Vanilla 随从当填充卡：没揭过的牌本来就该是“普通的一张”。</summary>
    public static Card FillerCard()
    {
        foreach (string id in FillerCandidates)
        {
            Card card = Cards.FromId(id);
            if (card != null && card.Implemented && card.Type == CardType.MINION) return card;
        }
        throw new InvalidOperationException("no vanilla filler card available (tried " + string.Join(", ", FillerCandidates) + ")");
    }

    /// <summary>开记录前建一副牌库：列表第一张洗牌关闭时最顶上（Game 构造会 Reverse 后入区）。</summary>
    public static List<Card> OpeningDeck(List<string> opening, Card filler)
    {
        var cards = new List<Card>();
        foreach (string id in opening)
        {
            if (id == null || ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId)) continue;
            cards.Add(Cards.FromId(id) ?? filler);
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
            if (id == null || ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId)) continue;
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
            if (id == null || ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId)) continue;
            string error = PlaceCard(game, player, deck, id, m - k, reserved);
            if (error != null) return error;
        }
        return null;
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
            card = TakeFiller(deck, reserved);
            if (card == null) return $"no filler left in p{player.PlayerId}'s deck for {id}";
            // 填充卡换实体：整张拿走，新的补上（张数不变）；入区走引擎自己的正路
            // （InsertIntoDeck 走 DeckZone.Add，重开 DECK 触发器）。
            deck.Remove(card);
            var created = Entity.FromCard(player, Cards.FromId(id));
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
            if (card.Card.Id == id && !reserved.Contains(card.Id)) return card;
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
    /// 但 pick 证明那张卡本来就在写记录那方的牌库里）：换掉一张填充卡，张数不变。它随后被
    /// 选择的效果按实体抽走，放哪个深度都一样。
    /// </summary>
    public static bool Plant(Game game, int playerNumber, string cardId)
    {
        var player = playerNumber == 1 ? game.Player1 : game.Player2;
        var deck = player.DeckZone;
        var filler = TakeFiller(deck, new HashSet<int>());
        if (filler == null) return false;
        deck.Remove(filler);
        var created = Entity.FromCard(player, Cards.FromId(cardId));
        Generic.InsertIntoDeck(player, created, 0);
        return true;
    }
}
