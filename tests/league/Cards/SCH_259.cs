using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 感知宝珠（SCH_259，引擎文件 Sets/League/SCH_259.cs）：1 费 0/4 的中立传说武器。「回合开始的序列会等选择」的规则场景在
// TurnStartChoiceProof，这里一张牌一组断言：宝珠和衍生牌「新的命运」。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SphereOfSapienceProof
{
    private const string Id = "SCH_259", NewFate = "SCH_259t";
    private const string Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre;

    [GroupProof("card-SCH_259")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, NewFate);
        ReplayTop();
        Numbers();
        Equipped();
        KeepsTheTopCard();
        ANewFate();
        TheWeaponBreaksOnItsLastDurability();
        NothingToLookAt();
        EachPlayerLooksAtOwnDeck();
        Smoke();
    }

    private static void ReplayTop()
    {
        var choice = new StepInfo { Kind = "choice", Turn = 5, Actor = 2, Pick = new() { Raptor },
            Draws = new() { new DrawEntry(2, Raptor, DrawEntry.Deck) },
            State = new StateInfo { P2 = new PlayerState { Weapon = new WeaponState { Card = Id } } } };
        var record = new ReplayRecord { Steps = new() { new StepInfo { Kind = "end_turn", Actor = 1, Turn = 4 }, choice } };
        MechanicProof.Check(ReplayExecute.SphereTop(record, 0, 2) == Raptor, "kept card is known before the turn starts");
        choice.Pick[0] = NewFate;
        MechanicProof.Check(ReplayExecute.SphereTop(record, 0, 2) == null, "a replacement draw never identifies the first card");
        choice.Pick[0] = Raptor;
        record.Source = new SourceInfo { Session = "solostone" };
        MechanicProof.Check(ReplayExecute.SphereTop(record, 0, 2) == null, "engine decks retain their own order");
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 1 && card[GameTag.ATK] == 0 && card[GameTag.DURABILITY] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            $"Sphere of Sapience is a 1 mana 0/4 neutral legend weapon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        var fate = Cards.FromId(NewFate);
        Check(fate.Type == CardType.SPELL && fate.Cost == 0 && !fate.Collectible, "A New Fate is an uncollectible 0 mana spell");
    }

    private static void Equipped()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(weapon?.Card.Id == Id && player.RemainingMana == 9, "played for 1 mana, it is the weapon");
        Check(weapon.AttackDamage == 0 && weapon.Durability == 4, $"it is equipped as a 0/4: {weapon.AttackDamage}/{weapon.Durability}");
        Check(weapon.ActivatedTrigger?.Type == TriggerType.TURN_START, "the weapon carries a start-of-turn trigger");
    }

    // 留下牌库顶的牌：这个回合照常抽到它，耐久不掉，牌库的次序不变。
    private static void KeepsTheTopCard()
    {
        var (game, player, _) = Armed();
        var (top, next) = (player.DeckZone.TopCard, player.DeckZone[player.DeckZone.Count - 2]);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        var offers = Offers(game, player);
        Check(offers.Length == 2 && offers[0] == top.Card.Id && offers[1] == NewFate, $"the top card and A New Fate are offered: {string.Join(", ", offers)}");
        int hand = player.HandZone.Count;
        MechanicProof.Answer(game, player, p => p.Card.Id == top.Card.Id);
        Check(player.HandZone.Count == hand + 1 && player.HandZone.Any(c => c.Id == top.Id) && player.DeckZone.TopCard.Id == next.Id,
            "keeping the card: the turn's draw takes it and the next one is on top");
        Check(player.Hero.Weapon?.Durability == 4, "keeping the card costs no Durability");
    }

    // 选新的命运：这张放到牌库底，武器失去 1 点耐久，这个回合抽到的是下一张。新的命运自己不进任何地方。
    private static void ANewFate()
    {
        var (game, player, weapon) = Armed();
        var (top, next) = (player.DeckZone.TopCard, player.DeckZone[player.DeckZone.Count - 2]);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Offers(game, player);
        var chosen = MechanicProof.Answer(game, player, p => p.Card.Id == NewFate);
        Check(chosen.Card.Id == NewFate && game.Step == Step.MAIN_ACTION, "A New Fate is chosen and the turn goes on");
        Check(weapon.Durability == 3, $"A New Fate costs 1 Durability: {weapon.Durability} left");
        Check(player.DeckZone.Count == deck - 1 && player.DeckZone[0].Id == top.Id, "the top card is put on the bottom of the deck");
        Check(player.HandZone.Count == hand + 1 && player.HandZone.Any(c => c.Id == next.Id) && !player.HandZone.Any(c => c.Id == top.Id),
            "the turn's draw takes the next card, a different one");
        Check(chosen.Zone != player.HandZone && chosen.Zone != player.DeckZone, "A New Fate itself is the choice, not a card that is played");
    }

    private static void TheWeaponBreaksOnItsLastDurability()
    {
        var (game, player, weapon) = Armed();
        weapon.Damage = 3;
        Check(weapon.Durability == 1 && player.Hero.Weapon == weapon, "the weapon is down to 1 Durability");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(Offers(game, player).Length == 2, "with 1 Durability left the weapon still asks");
        MechanicProof.Answer(game, player, p => p.Card.Id == NewFate);
        Check(player.Hero.Weapon == null && player.HandZone.Count == 1, "A New Fate on the last Durability destroys the weapon; the draw still follows");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Step == Step.MAIN_ACTION && MechanicProof.PendingOptions(game, player) == 0 && player.HandZone.Count == 2,
            "the next turn starts without a choice: the weapon is gone");
    }

    private static void NothingToLookAt()
    {
        var (game, player, _) = Armed();
        while (player.DeckZone.Count > 0) player.DeckZone.Draw();
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Step == Step.MAIN_ACTION && MechanicProof.PendingOptions(game, player) == 0, "an empty deck: no choice");
        Check(player.Hero.Damage == 1 && player.Hero.Weapon?.Durability == 4, "the turn's draw is the usual fatigue and the weapon keeps its Durability");
    }

    private static void EachPlayerLooksAtOwnDeck()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Raptor, Ogre), MechanicProof.Deck(Ogre, Raptor));
        var (first, second) = (game.Player1, game.Player2);
        Arm(first);
        MechanicProof.EndTurn(first);
        Arm(second);
        var (firstTop, secondTop) = (first.DeckZone.TopCard, second.DeckZone.TopCard);
        MechanicProof.EndTurn(second);
        Check(game.CurrentPlayer == first && game.Step == Step.MAIN_START_TRIGGERS, $"the first player's next turn stops the same way: step {game.Step}");
        var offers = Offers(game, first);
        Check(offers.Length == 2 && offers[0] == firstTop.Card.Id && offers[1] == NewFate, $"the first player is offered their own top card: {string.Join(", ", offers)}");
        MechanicProof.Answer(game, first, p => p.Card.Id == firstTop.Card.Id);
        MechanicProof.EndTurn(first);
        Check(game.CurrentPlayer == second && game.Step == Step.MAIN_START_TRIGGERS, $"then the opponent's turn stops too: step {game.Step}");
        offers = Offers(game, second);
        Check(offers.Length == 2 && offers[0] == secondTop.Card.Id && offers[1] == NewFate, $"the opponent is offered their own top card: {string.Join(", ", offers)}");
        Check(first.Hero.Weapon?.Durability == 4 && second.Hero.Weapon?.Durability == 4, "asking costs nobody's Durability");
        int hand = second.HandZone.Count;
        MechanicProof.Answer(game, second, p => p.Card.Id == secondTop.Card.Id);
        Check(second.HandZone.Count == hand + 1 && second.HandZone.Any(c => c.Id == secondTop.Id), "the opponent's draw follows");
    }

    private static void Smoke()
    {
        // 每局里新的命运被摆出来几次（它每被摆出来一次就是问了一次）。
        Game current = null;
        int seen = 0, total = 0;
        var run = MechanicProof.Smoke("sphere", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (!ReferenceEquals(game, current)) { current = game; seen = 0; }
            int now = game.IdEntityDic.Values.OfType<Spell>().Count(p => p.Card.Id == NewFate);
            total += Math.Max(0, now - seen);
            seen = Math.Max(seen, now);
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sphere of Sapience was played in the smoke games");
        Console.WriteLine("  the weapon asked " + total + " times in the smoke games");
        Check(total > 0, "the weapon asked in the smoke games");
    }

    // 新开一局，给一号玩家装上感知宝珠（法力摆满，手牌只留它）。返回 (game, player, weapon)。牌库顶是哪张到现场再读：
    // 换手牌会把开局发到的牌挪到牌库底。
    private static (Game Game, Controller Player, Weapon Weapon) Armed()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Raptor, Ogre), MechanicProof.Deck());
        Arm(game.Player1);
        return (game, game.Player1, game.Player1.Hero.Weapon);
    }

    private static void Arm(Controller player)
    {
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Weapon?.Card.Id == Id, "Sphere of Sapience is equipped");
    }

    private static string[] Offers(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        Check(pending != null, "a decision is pending for " + player.Name);
        return pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
