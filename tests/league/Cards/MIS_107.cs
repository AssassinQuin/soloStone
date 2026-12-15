using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 玩具故障（MIS_107，引擎文件 Sets/League/MIS_107.cs）：2 费法师奥术法术，
// 「造成$3点伤害，随机分配到所有敌方随从身上。如果你的牌库中没有随从牌，再造成$3点。」
// 断言：卡表数值；三个 7/7 敌方随从分 3 点（有随从的牌库）、分 6 点（纯法术牌库）；法术伤害两段各加一遍（3+1、3+1 共 8 点）；
// 没有敌方随从就什么都不打、英雄不掉血；冒烟。断言用总伤（不是分给谁）：随机分配的结果本身不定。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MIS_107Proof
{
    private const string Id = "MIS_107";
    private const string Golem = MechanicProof.Golem;   // CS2_186，7/7
    private const string Geomancer = "CS2_142";         // 2 费 2/2，法术伤害 +1

    [GroupProof("card-MIS_107")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SplitThreeWithMinionsInDeck();
        DoublesWithoutMinionsInDeck();
        SpellDamageAddsToBothHalves();
        NoEnemyMinionsIsSilent();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 2 && card.Class == CardClass.MAGE
            && card.Rarity == Rarity.RARE && card[GameTag.SPELL_SCHOOL] == 1,
            $"Malfunction is a 2 mana rare Mage Arcane spell: {card.Cost} mana, school {card[GameTag.SPELL_SCHOOL]}");
    }

    private static int TotalEnemyDamage(Game game) => game.Player2.BoardZone.Sum(m => m.Damage);

    private static void SplitThreeWithMinionsInDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(game.Player2, Golem);
        LeagueCardsProof.Summon(game.Player2, Golem);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(TotalEnemyDamage(game) == 3 && game.Player2.BoardZone.All(m => m.Damage < 7)
            && game.Player2.Hero.Damage == 0 && game.Player1.Hero.Damage == 0,
            $"3 damage split among enemy minions only, heroes untouched: {TotalEnemyDamage(game)} damage on board, hero {game.Player2.Hero.Damage}");
    }

    private static void DoublesWithoutMinionsInDeck()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId("CS2_029"), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(game.Player2, Golem);
        Check(!player.DeckZone.Any(c => c.Card.Type == CardType.MINION), "the deck holds no minion cards");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(TotalEnemyDamage(game) == 6 && game.Player2.BoardZone.All(m => m.Damage < 7),
            $"with no minion in the deck it deals 3 again: {TotalEnemyDamage(game)} damage in total");
    }

    private static void SpellDamageAddsToBothHalves()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId("CS2_029"), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Geomancer);
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(game.Player2, Golem);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(TotalEnemyDamage(game) == 8 && game.Player2.BoardZone.All(m => m.Damage < 7),
            $"with Spell Damage +1 each $3 half becomes 4: {TotalEnemyDamage(game)} damage in total");
    }

    private static void NoEnemyMinionsIsSilent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(TotalEnemyDamage(game) == 0 && game.Player2.Hero.Damage == 0,
            $"with no enemy minions nothing is hit: board {TotalEnemyDamage(game)}, hero {game.Player2.Hero.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke(Id, new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Malfunction was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
