using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 无底玩具箱（TOY_851，引擎文件 Sets/League/TOY_851.cs）：2 费德鲁伊奥术法术，「从你的牌库中发现一张牌。
// 如果你拥有法术伤害，复制发现的牌。」
// 断言：卡表数值；非快枪式的牌库发现（选项是牌库原实体、任意类型，选中的被抽走、没选中的留下、
// 没有法术伤害就没有复制）；有法术伤害时选中的进手再进一张它的复制（复制是新实体）；手牌满时复制被烧；
// 牌库空就不开选择；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_851Proof
{
    private const string Id = "TOY_851";
    private const string Fireball = "CS2_029";           // 火球术，法术
    private const string ArcaneIntellect = "CS2_023";    // 奥术智慧，法术
    private const string MurlocRaider = "CS2_168";       // 鱼人袭击者，随从——发现的「一张牌」不限类型
    private const string OgreMagi = "CS2_197";           // 食人魔法师，4 费 4/4，法术伤害 +1
    private static readonly string[] DeckCards = { Fireball, ArcaneIntellect, MurlocRaider };

    [GroupProof("card-TOY_851")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DiscoversFromOwnDeckWithoutSpellDamage();
        CopiesWithSpellDamage();
        CopyBurnsWithFullHand();
        EmptyDeckNothingHappens();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DRUID
            && card[GameTag.SPELL_SCHOOL] == 1 && card[GameTag.DISCOVER] == 1,
            $"Bottomless Toy Chest is a 2 mana Druid arcane spell with Discover: cost {card.Cost}, "
            + $"class {card.Class}, school {card[GameTag.SPELL_SCHOOL]}");
        Check(Cards.FromId(OgreMagi).SpellPower == 1, "the spell damage dummy carries Spell Damage 1");
    }

    // 牌表：只有三个身份（各 10 张）——「发现一张牌」不过类型，牌库里不能有别的小精灵身份，
    // 否则三选就是在四个组里随机抽组，选项不齐。
    private static List<Card> DeckOfThree() =>
        Enumerable.Repeat(Cards.FromId(Fireball), 10)
            .Concat(Enumerable.Repeat(Cards.FromId(ArcaneIntellect), 10))
            .Concat(Enumerable.Repeat(Cards.FromId(MurlocRaider), 10)).ToList();

    // 读挂着的选择的选项实体（PickExisting 的选项就是牌库原实体）。
    private static IPlayable[] Offers(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().First(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        return pending.Options.Select(o => (IPlayable)game.IdEntityDic[o.EntityId]).ToArray();
    }

    private static void DiscoversFromOwnDeckWithoutSpellDamage()
    {
        var game = MechanicProof.NewGame(DeckOfThree(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 2);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the spell opens the discover with three options");
        var offers = Offers(game, player);
        Check(offers.All(o => o.Zone == player.DeckZone), "the offers are the deck's own cards");
        Check(offers.Select(o => o.Card.Id).OrderBy(p => p).SequenceEqual(DeckCards.OrderBy(p => p)),
            "the three deck cards are offered once each, any type: " + string.Join(", ", offers.Select(o => o.Card.Type)));
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, prefer: c => c.Card.Id == MurlocRaider);
        Check(picked.Zone == player.HandZone, $"the discovered card was drawn into hand: {picked.Zone.Type}");
        Check(player.DeckZone.Count == deckBefore - 1, $"the deck lost the picked card: {player.DeckZone.Count} vs {deckBefore}");
        Check(player.DeckZone.Count(p => p.Card.Id == picked.Card.Id) == 9,
            $"one copy of the picked card left the deck: {player.DeckZone.Count(p => p.Card.Id == picked.Card.Id)} remain");
        Check(player.HandZone.Count(p => p.Card.Id == picked.Card.Id) == 1,
            "without Spell Damage there is no copy: exactly one in hand");
    }

    private static void CopiesWithSpellDamage()
    {
        var game = MechanicProof.NewGame(DeckOfThree(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, OgreMagi);
        MechanicProof.Mana(player, 10);
        var ogre = MechanicProof.InHand(player, OgreMagi);
        MechanicProof.Play(player, ogre);
        Check(player.BoardZone.Single().SpellPower == 1, "set up: the Ogre Magi is on the board with Spell Damage 1");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var listener = new MechanicProof.DiscoverListener(player);
        var picked = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, prefer: c => c.Card.Id == Fireball);
        Check(player.HandZone.Count(p => p.Card.Id == picked.Card.Id) == 2,
            $"with Spell Damage the discovered card is copied: {player.HandZone.Count(p => p.Card.Id == picked.Card.Id)} in hand");
        Check(player.HandZone.Select(p => p.Id).Distinct().Count() == player.HandZone.Count,
            "the copy is its own entity, not the drawn one twice");
    }

    private static void CopyBurnsWithFullHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        // 法术伤害从场上的食人魔法师来（直接入场，场上没有别的随从，占一个位置是安全的）。
        var ogre = Entity.FromCard(player, Cards.FromId(OgreMagi)) as Minion;
        Generic.SummonBlock(game, ogre, -1, null);
        // 手牌十张（无底玩具箱加九张小精灵）：打出后剩九张，选中的进手到十张，复制照原路烧进墓地。
        var fillers = Enumerable.Repeat(MechanicProof.Wisp, 9).Prepend(Id).ToArray();
        MechanicProof.SetHand(player, fillers);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 9, $"the play freed one slot: {player.HandZone.Count}");
        var picked = MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == 10, $"the drawn card filled the hand: {player.HandZone.Count}");
        Check(picked.Zone == player.HandZone,
            "the drawn card is in hand; the copy found the hand full");
        Check(player.GraveyardZone.Count(p => p.Card.Id == picked.Card.Id) == 1,
            $"the copy was burnt to the graveyard: {player.GraveyardZone.Count(p => p.Card.Id == picked.Card.Id)}");
    }

    private static void EmptyDeckNothingHappens()
    {
        var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList();
        deck[9] = Cards.FromId(Id);   // 第 6 张抽进手牌（手牌到十张为止），其余的抽牌全部烧掉
        var game = MechanicProof.NewGame(deck, MechanicProof.Deck());
        var player = game.Player1;
        // 抽空牌库：无底玩具箱在手牌里，牌库空。
        while (!player.DeckZone.IsEmpty) Generic.Draw(player);
        Check(player.DeckZone.IsEmpty && player.HandZone.Any(p => p.Card.Id == Id),
            "set up: the deck is empty and the spell was drawn");
        Check(player.CurrentSpellPower == 0, "no Spell Damage around");
        MechanicProof.Mana(player, 2);
        int handBefore = player.HandZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.PendingOptions(game, player) == 0, "an empty deck opens no discover");
        Check(player.HandZone.Count == handBefore - 1, $"nothing was added to the hand: {player.HandZone.Count}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bottomless-toy-chest", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bottomless Toy Chest was played in the smoke games");
        Console.WriteLine("  Bottomless Toy Chest was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
