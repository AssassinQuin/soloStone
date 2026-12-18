using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 食物大战（VAC_533，引擎文件 Sets/League/VAC_533.cs）：3 费的战士法术，
// 「为你的对手召唤一份0/4的主菜。当它死亡时，从你的牌库中召唤一个随从。」
// 一张牌一组断言：卡表数值（法术 3 费；主菜 0/4、带亡语）、主菜进对手的战场、主菜死掉时从施法者的牌库召唤随从、
// 牌库里没有随从就不召唤、施法者场满不召唤（牌留在牌库）、对手场满时法术不发生、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class VAC_533Proof
{
    private const string Id = "VAC_533", Token = "VAC_533t";
    // 施法者牌库里的随从填料：河流鳄鱼 CS2_120（MechanicProof 里的经典牌，2/3 野兽）；对手牌库全小精灵。
    private const string DeckMinion = "CS2_120";

    [GroupProof("card-VAC_533")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        EntreeForTheOpponent();
        NoMinionInDeck();
        CastersBoardFull();
        OpponentsBoardFull();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 3
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.EPIC,
            $"Food Fight is a 3 mana Warrior Epic spell: {card.Cost} mana");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.DEATHRATTLE] == 1
            && token[GameTag.ATK] == 0 && token[GameTag.HEALTH] == 4,
            $"the Entrée is a 0/4 with a Deathrattle: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    // 打出法术：主菜进对手的战场（施法者的战场不动），0/4；主菜死掉时从施法者的牌库
    // 随机召唤一个随从（牌库全是同一种随从，哪一张都一样），牌库少一张。
    private static void EntreeForTheOpponent()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(DeckMinion), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 0, "the caster's own board stays empty");
        var opponent = game.Player2;
        Check(opponent.BoardZone.Count == 1 && opponent.BoardZone[0].Card.Id == Token,
            "the Entrée is summoned for the opponent");
        var entree = opponent.BoardZone[0];
        Check(entree.AttackDamage == 0 && entree.Health == 4,
            $"the Entrée is a 0/4 in play: {entree.AttackDamage}/{entree.Health}");

        var caster = player;
        entree = caster.Opponent.BoardZone[0];
        int deckBefore = caster.DeckZone.Count;
        Check(deckBefore > 0, $"the caster's deck still holds minions: {deckBefore}");
        MechanicProof.Damage(game, entree, 4);
        Check(entree.Zone == caster.Opponent.GraveyardZone, "the Entrée died");
        Check(caster.BoardZone.Count == 1 && caster.BoardZone[0].Card.Id == DeckMinion
            && caster.DeckZone.Count == deckBefore - 1,
            $"a minion from the caster's deck was summoned when the Entrée died: {caster.BoardZone[0].Card.Id}, deck {deckBefore} -> {caster.DeckZone.Count}");
    }

    // 牌库里没有随从牌（全是法术）：主菜死掉时什么都不召唤，牌库不变。
    private static void NoMinionInDeck()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId("CS2_029"), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var entree = game.Player2.BoardZone[0];
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, entree, 4);
        Check(player.BoardZone.Count == 0 && player.DeckZone.Count == deckBefore,
            $"no minion in the deck: nothing is summoned, the deck is unchanged ({deckBefore})");
    }

    // 施法者的战场满（七个随从）：主菜死掉时不召唤，牌库不变，后面的动作照走。
    private static void CastersBoardFull()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(DeckMinion), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        for (int i = 0; i < 7; i++)
            LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        Check(player.BoardZone.IsFull, "the caster's board is full");
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var entree = game.Player2.BoardZone[0];
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, entree, 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone.All(m => m.Card.Id == MechanicProof.Ogre)
            && player.DeckZone.Count == deckBefore,
            $"the caster's board is full: nothing is summoned, the deck is unchanged ({deckBefore})");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    // 对手的战场满：法术打出时不发生，对手场上没有主菜。
    private static void OpponentsBoardFull()
    {
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(DeckMinion), 30),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        for (int i = 0; i < 7; i++)
            LeagueCardsProof.Summon(game.Player2, MechanicProof.Ogre);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Player2.BoardZone.Count == 7 && game.Player2.BoardZone.All(m => m.Card.Id == MechanicProof.Ogre)
            && player.BoardZone.Count == 0,
            "the opponent's board is full: no Entrée is summoned");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("food-fight", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Food Fight was played in the smoke games");
        Console.WriteLine("  Food Fight was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
