using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 雪莲幼苗（TTN_930，引擎文件 Sets/League/TTN_930.cs）：3 费德鲁伊法术；绽放后是雪莲成株（TTN_930t）。
// 「抽一张牌。获得5点护甲值。（在3回合后绽放。）」绽放本身的规则在 BlossomProof。
internal static class TTN_930Proof
{
    private const string Id = "TTN_930";
    private const string Blossom = "TTN_930t";

    [GroupProof("card-TTN_930")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Blossom);
        var seedling = Cards.FromId(Id);
        Check(seedling.Cost == 3 && seedling.Type == CardType.SPELL && seedling.Class == CardClass.DRUID && seedling[GameTag.SPELL_SCHOOL] == 4,
            $"3 mana Druid Nature spell: {seedling.Cost} mana, {seedling.Type}, {seedling.Class}, school {seedling[GameTag.SPELL_SCHOOL]}");
        Check(seedling[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3 && seedling.HandProgress?.TargetId == Blossom && seedling.HandProgress.Initial == 3
            && seedling.HandProgress.Mode == HandProgressMode.OwnerTurnEnds, "it Blossoms in 3 turns into TTN_930t");
        var blossom = Cards.FromId(Blossom);
        Check(blossom.Cost == 3 && blossom.Type == CardType.SPELL && blossom.HandProgress == null && !blossom.Collectible,
            "the Blossomed card is an uncollectible 3 mana spell that does not count down");
        DrawAndArmor(Id, 1, 5);
        DrawAndArmor(Blossom, 2, 10);
    }

    // 抽牌数和护甲值照卡面；手牌是满的也照抽（满了的在路上烧掉）。
    private static void DrawAndArmor(string played, int draws, int armor)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, played);
        int deck = player.DeckZone.Count;
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, played));
        Check(player.DeckZone.Count == deck - draws && player.HandZone.Count == draws && player.Hero.Armor == armor,
            $"{played}: draws {draws} and gains {armor} Armor: deck {deck} -> {player.DeckZone.Count}, hand {player.HandZone.Count}, armor {player.Hero.Armor}");

        var full = MechanicProof.NewGame();
        var holder = full.Player1;
        MechanicProof.SetHand(holder, Enumerable.Repeat(MechanicProof.Coin, 9).Concat(new[] { played }).ToArray());
        int before = holder.DeckZone.Count;
        MechanicProof.Mana(holder, 3);
        MechanicProof.Play(holder, MechanicProof.InHand(holder, played));
        Check(holder.HandZone.Count == 10 && holder.Hero.Armor == armor && holder.DeckZone.Count == before - draws,
            $"{played} from a full hand: the draws fill the slot and burn, no error: hand {holder.HandZone.Count}, deck {before} -> {holder.DeckZone.Count}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
