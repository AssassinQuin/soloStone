using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 米达，纯净圣光（ONY_028，引擎文件 Sets/League/ONY_028.cs）：6 费 4/6 的牧师传说随从，
// 「圣盾，吸血，亡语：将一块碎片洗入你的牌库。抽到碎片时，重新召唤米达。」一组断言：卡表数值、亡语洗碎片进牌库、
// 抽到碎片时召唤一只新的米达、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ONY_028Proof
{
    private const string Id = "ONY_028", Fragment = "ONY_028t";

    [GroupProof("card-ONY_028")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Fragment);
        Numbers();
        DeathrattleShufflesTheFragment();
        DrawnFragmentResummonsMida();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.LEGENDARY && card[GameTag.DIVINE_SHIELD] == 1
            && card[GameTag.LIFESTEAL] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Mi'da is a 6 mana 4/6 Priest legendary with Divine Shield, Lifesteal and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var fragment = Cards.FromId(Fragment);
        Check(fragment.Type == CardType.SPELL && fragment[GameTag.CASTSWHENDRAWN] == 1,
            $"Fragment of Mi'da is a spell that casts when drawn: {fragment.Type}, drawn {fragment[GameTag.CASTSWHENDRAWN]}");
    }

    private static void DeathrattleShufflesTheFragment()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var mida = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(mida.HasDivineShield && mida[GameTag.LIFESTEAL] == 1, "Mi'da is on the board with Divine Shield and Lifesteal");
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, mida, 1); // pops the Divine Shield
        MechanicProof.Damage(game, mida, 6); // lethal
        Check(mida.Zone != player.BoardZone, "Mi'da died");
        Check(player.DeckZone.Count == deckBefore + 1 && player.DeckZone.Count(p => p.Card.Id == Fragment) == 1,
            $"the Deathrattle shuffled one Fragment into the deck: {player.DeckZone.Count} cards, {player.DeckZone.Count(p => p.Card.Id == Fragment)} Fragment");
    }

    private static void DrawnFragmentResummonsMida()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, Fragment);
        int handBefore = player.HandZone.Count;
        Generic.Draw(player);
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1,
            $"drawing the Fragment summons Mi'da: board {string.Join(", ", player.BoardZone.Select(m => m.Card.Id))}");
        var mida = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(mida.AttackDamage == 4 && mida.Health == 6 && mida.HasDivineShield && mida[GameTag.LIFESTEAL] == 1,
            $"the resummoned Mi'da is a 4/6 with Divine Shield and Lifesteal: {mida.AttackDamage}/{mida.Health}");
        Check(player.HandZone.Count == handBefore && player.HandZone.All(p => p.Card.Id != Fragment),
            "the cast Fragment is not left in the hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("mida-pure-light", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Mi'da was played in the smoke games");
        System.Console.WriteLine("  Mi'da was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
