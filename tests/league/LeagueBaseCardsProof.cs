using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 上游的基础卡在联赛对局里出过的错，修好一条钉一条。来源是 2026-12-13 那 39,060 局完全可模拟的对战（追踪表第 3 节）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueBaseCardsProof
{
    private const string Tiger = "TRL_309", TigerToken = "TRL_309t", Togwaggle = "JAIL_852", Bolvar = "GVG_063";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-base-cards")]
    internal static void Run()
    {
        SpiritOfTheTiger();
        Merithra();
        JepettoJoybuzz();
        ASummonedDeckCardLeavesTheDeck();
        ShuffledHandsKeepWhatTheCardsGained();
        Console.WriteLine("PASS league base cards: Spirit of the Tiger summons its Tiger through the engine, a 0/0 dies at once,"
            + " and the Tiger's definition is never changed; Merithra brings a dead Zilliax back as it was built, with its modules;"
            + " Jepetto Joybuzz draws two minions as cards, not as deck positions, when the first one's when-drawn effect"
            + " takes the second; a minion summoned out of the deck is no longer listed in the deck; Togwaggle's shuffle moves a"
            + " card that gained Attack in hand without throwing, and each hand keeps its size, its cards and what they gained");
    }

    // 流浪商人之王托瓦格尔（JAIL_852，8 费 5/5）：「战吼：将双方玩家的手牌放在一起洗混。」wiki 的备注（2026-12-13 下载原页读过）：
    // 「This card shuffles both hands together, then deals back a number of cards to each player equal to how many they had after
    // this card was played.」以前有一局抛空引用（2026-12-13 夜并进 main（类 D、E、C）之后重打的 39,060 局里 2 局没打完）：洗手的
    // 规则把「身上挂着持续效果」当成「自己带着光环」，去开一张没有光环的牌的光环（Actions/SwapRules.cs 的 ShuffleHands）。
    // 那一局里是伯瓦尔·弗塔根（GVG_063）：「如果这张牌在你的手牌中，每当一个友方随从死亡，便获得+1攻击力」，涨的攻击是挂在
    // 牌上的持续附魔，这张牌没有光环。三局的手牌数各不相同，分法跟着变：出牌人的伯瓦尔换到对面去的那一局以前必抛。
    private static void ShuffledHandsKeepWhatTheCardsGained()
    {
        var card = Cards.FromId(Togwaggle);
        Check(card.Type == CardType.MINION && card.Cost == 8 && card.ATK == 5 && card.Health == 5,
            $"Togwaggle, Smuggler King is an 8 mana 5/5: {card.Cost} mana {card.ATK}/{card.Health}");
        int printed = Cards.FromId(Bolvar).ATK, crossed = 0;
        for (int mine = 1; mine <= 3; mine++)
        {
            var game = LeagueCardsProof.NewGame(true, MechanicProof.Coin);
            var (player, foe) = (game.Player1, game.Player2);
            LeagueCardsProof.SetHand(game, player, Enumerable.Repeat(Bolvar, mine).ToArray());
            LeagueCardsProof.SetHand(game, foe, Togwaggle, Bolvar);
            // 两边各死一个随从：各自手里的伯瓦尔涨 1 点攻击。
            var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
            MechanicProof.Damage(game, wisp, 1);
            game.DeathProcessingAndAuraUpdate();
            MechanicProof.EndTurn(player);
            wisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
            MechanicProof.Damage(game, wisp, 1);
            game.DeathProcessingAndAuraUpdate();
            var gained = player.HandZone.Concat(foe.HandZone).Where(c => c.Card.Id == Bolvar).ToArray();
            Check(gained.Length == mine + 1 && gained.All(c => c[GameTag.ATK] == printed + 1),
                $"each Bolvar gained Attack in its owner's hand: [{string.Join(", ", gained.Select(c => c[GameTag.ATK]))}], printed {printed}");
            var dealt = MechanicProof.InHand(foe, Bolvar);
            var before = player.HandZone.Concat(foe.HandZone).Where(c => c.Card.Id != Togwaggle).Select(c => c.Card.Id).OrderBy(id => id).ToArray();
            int theirs = foe.HandZone.Count - 1;                      // 托瓦格尔自己打出以后离开手牌
            MechanicProof.Mana(foe, 10);
            MechanicProof.Play(foe, MechanicProof.InHand(foe, Togwaggle));
            if (dealt.Zone == player.HandZone) crossed++;
            var hands = player.HandZone.Concat(foe.HandZone).ToArray();
            Check(foe.BoardZone.Any(m => m.Card.Id == Togwaggle) && player.HandZone.Count == mine && foe.HandZone.Count == theirs
                && hands.Select(c => c.Card.Id).OrderBy(id => id).SequenceEqual(before) && hands.All(c => c.Zone == c.Controller.HandZone)
                && gained.All(c => c[GameTag.ATK] == printed + 1),
                $"the shuffle keeps each hand's size, every card and what the cards gained: {mine} and {theirs} cards,"
                + $" Attack [{string.Join(", ", gained.Select(c => c[GameTag.ATK]))}]");
            Check(Invariants.Check(game).Count == 0, "the simulator's invariants hold: " + string.Join("; ", Invariants.Check(game)));
        }
        Check(crossed > 0, $"in at least one of the three shuffles the caster's Bolvar lands in the other hand: {crossed}");
    }

    // 经由任务栈从别的区域召唤上场的随从离开原来的区域（Tasks/SimpleTasks/SummonTask.cs）。引擎的 Add 不会把牌从原来的区域摘掉
    // （docs/PITFALLS.md），牌库里的牌被召唤以后还列在牌库里，成了一张「幽灵」。2026-12-13 的 39,060 局里 4 局没打完：
    // Madam Goya（CFM_672，引擎基础文件里是补丁 28.2 之前的「交换」版）的战吼被铜须布朗卜翻倍，目标随从第二次从牌库拉上场，
    // 牌库里还列着它；它在场上受了致命伤死去，下一回合抽到的却是同一个实体，带着 6 点伤害、0 血入场（黄金狗头人 2 局、
    // 巴罗夫领主 1 局）；另一局是自助大餐（VAC_528）选中了牌库里那张已经在场上的牌。
    // 牌表从顶往下是四张硬币（三张起手、一张第一回合抽），然后是牌库里唯一的一个随从 Ogre。
    private static void ASummonedDeckCardLeavesTheDeck()
    {
        var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 4).Concat(new[] { Cards.FromId(MechanicProof.Ogre) })
            .Concat(Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 25)).ToList();
        var game = LeagueCardsProof.NewGame(true, deck, Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 30), new[] { "CFM_672" });
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "LOE_077");          // Brann Bronzebeard: Battlecries trigger twice
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Mana(player, 10);
        var goya = MechanicProof.InHand(player, "CFM_672");
        MechanicProof.Play(player, goya, boar);

        // 第一遍：Ogre 离开牌库上场，野猪进牌库；第二遍：牌库里唯一的随从是野猪，它被拉回场上。
        Check(player.BoardZone.Count == 4 && boar.Zone == player.BoardZone
            && player.BoardZone.Any(m => m.Card.Id == MechanicProof.Ogre) && player.BoardZone.Contains(goya),
            $"the Ogre and the Boar are both on the board with Brann and Madam Goya: {player.BoardZone.Count} minions,"
            + $" the Boar is in {boar.Zone?.Type}");
        Check(player.DeckZone.Count == deckBefore - 1 && player.DeckZone.All(c => c.Zone == player.DeckZone && c is not Minion),
            $"the deck lists no minion and no card that is elsewhere: {player.DeckZone.Count} cards,"
            + $" {player.DeckZone.Count(c => c.Zone != player.DeckZone)} elsewhere");
        Check(boar.Health == 1 && !boar.ToBeDestroyed, $"the Boar came back undamaged: {boar.Health} health");

        // 它在场上死了，牌库里没有它：之后抽不到一具尸体。
        MechanicProof.Damage(game, boar, 2);
        game.DeathProcessingAndAuraUpdate();
        Check(boar.Zone == player.GraveyardZone && player.DeckZone.All(c => c.Card.Id != MechanicProof.Boar),
            "the Boar dies into the graveyard and the deck never lists it");
        Check(Invariants.Check(game).Count == 0, "the simulator's invariants hold: " + string.Join("; ", Invariants.Check(game)));
    }

    // 耶比托·乔巴斯（DAL_752）：「战吼：从你的牌库抽两张随从牌。将其攻击力、生命值和法力值消耗改为 1。」它从牌库顶那张定下的抽起。
    // 先抽到的那张带着「抽到时」的效果时（TLC_513t2，Interrogation 洗进牌库的：抽到时召唤自己并补抽一张），牌库就变了：
    // 补抽走的是牌库顶，也就是定下的第二张；第二张再按开始时的位置去抽就越界（2026-12-13 的 39,060 局里 2 局没打完）。
    // 现在按实体抽，被补抽走的那张不再抽（近似，见 DrawMinionTask）。牌表从顶往下是四张硬币（三张起手、一张第一回合抽），
    // 然后是牌库最后两张。
    private static void JepettoJoybuzz()
    {
        var coins = Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 24).ToList();
        foreach (var (first, second, rest, what) in new[] {
            (MechanicProof.Ogre, MechanicProof.Ogre, coins, "plain"),
            ("TLC_513t2", MechanicProof.Ogre, Enumerable.Empty<Card>(), "ninja") })
        {
            var deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 4)
                .Concat(new[] { Cards.FromId(first), Cards.FromId(second) }).Concat(rest).ToList();
            var game = LeagueCardsProof.NewGame(true, deck, Enumerable.Repeat(Cards.FromId(MechanicProof.Coin), 30), new[] { "DAL_752" });
            var player = game.Player1;
            Check(player.DeckZone.TopCard.Card.Id == first, $"the {what} minion is on top of the deck");
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, "DAL_752"));
            var ogres = player.HandZone.Where(c => c.Card.Id == MechanicProof.Ogre).ToList();
            var ogre = ogres.FirstOrDefault();
            Check(ogre != null, $"{what}: the Ogre is in hand afterwards");
            Console.WriteLine($"  Jepetto ({what}): the Ogre in hand is {ogre.Cost} mana {ogre[GameTag.ATK]}/{ogre[GameTag.HEALTH]}");
            if (what == "plain")
            {
                Check(ogres.Count == 2, "both minions were drawn");
                Check(ogres.All(c => c[GameTag.ATK] == 1 && c[GameTag.HEALTH] == 1 && c.Cost == 1),
                    "both are set to 1/1 for 1");
            }
            else
            {
                Check(player.DeckZone.IsEmpty, "the deck is empty: the Ninja and its replacement draw took the last two cards");
                var ninja = player.BoardZone.SingleOrDefault(m => m.Card.Id == "TLC_513t2");
                Check(ninja != null, "the Ninja's when-drawn effect summoned it");
                Console.WriteLine($"  the Ninja Jepetto drew is on the board as {ninja.AttackDamage}/{ninja.Health}"
                    + $" (printed {Cards.FromId("TLC_513t2").ATK}/{Cards.FromId("TLC_513t2").Health})");
                Check(ogres.Count == 1 && ogre[GameTag.ATK] == Cards.FromId(MechanicProof.Ogre).ATK
                    && ogre[GameTag.HEALTH] == Cards.FromId(MechanicProof.Ogre).Health && ogre.Cost == Cards.FromId(MechanicProof.Ogre).Cost,
                    "the Ogre came with the replacement draw, not with Jepetto: unchanged");
            }
            Check(game.State == State.RUNNING, $"{what}: the Battlecry ran through");
        }
    }

    // 麦琳瑟拉（EDR_238）：「战吼：复活本局死亡过的所有不同的友方随从，费用不低于 8 的。」齐利亚克斯是两个模块在构筑时合成的，
    // 复活出来的是墓地里的那一份定义，带着模块。以前按卡牌 ID 重新查，查到的是 0 费 0/0 的可收集卡，0 血的空壳留在场上
    // （2026-12-13 的 39,060 局里 3 局没打完）。数值从打出去的那一只身上读。
    private static void Merithra()
    {
        var game = SideboardProof.ZilliaxGame(SideboardProof.Virus, SideboardProof.Perfect);
        var player = game.Player1;
        var zilliax = player.HandZone.Single(c => c.Card.Id == SideboardProof.Zilliax);
        int cost = zilliax.Cost, attack = zilliax[GameTag.ATK], health = zilliax[GameTag.HEALTH];
        Check(cost >= 8, $"Virus and Perfect make a Zilliax Merithra can return: {cost} mana");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, zilliax);
        var played = player.BoardZone.Single(m => m.Card.Id == SideboardProof.Zilliax);
        played.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 0, "the Zilliax is dead");

        MechanicProof.SetHand(player, "EDR_238");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, "EDR_238"));
        var back = player.BoardZone.SingleOrDefault(m => m.Card.Id == SideboardProof.Zilliax);
        Check(back != null, "Merithra brings the Zilliax back");
        Console.WriteLine($"  the Zilliax Merithra raised: {back.Cost} mana {back.AttackDamage}/{back.Health}");
        Check(back.AttackDamage == attack && back.Health == health && back.Cost == cost && back.HasTaunt && back[GameTag.DIVINE_SHIELD] == 1,
            $"it comes back as it was built, with its modules: {cost} mana {attack}/{health} with Taunt and Divine Shield,"
            + $" got {back.Cost} mana {back.AttackDamage}/{back.Health}");
    }

    // 猛虎之灵（TRL_309）：你施放法术之后，召唤一个属性值等于其法力值消耗的虎。硬币召出来的 0/0 当场死掉；
    // 以前它被直接放进战场，0 血的虎一直留着（野猪术对 N'Zoth Rogue 的 7 局没打完）。数值记在虎自己的实体上，不改共享的定义。
    private static void SpiritOfTheTiger()
    {
        var game = LeagueCardsProof.NewGame(true, Tiger);
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Tiger, MechanicProof.Coin, "CS2_025");
        LeagueCardsProof.Summon(player, Tiger);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Coin));
        Check(player.BoardZone.All(minion => minion.Card.Id != TigerToken), "a 0-Cost spell leaves no Tiger on the board: the 0/0 dies at once");
        Check(player.BoardZone.All(minion => minion.Health > 0), "nothing on the board is at 0 health");
        Check(Cards.FromId(TigerToken).ATK == 1 && Cards.FromId(TigerToken).Health == 1, "the Tiger's definition is not changed");

        // 火焰爆裂的费用从卡表读；虎的属性值等于它。
        IPlayable explosion = MechanicProof.InHand(player, "CS2_025");
        int cost = explosion.Cost;
        MechanicProof.Play(player, explosion);
        var tiger = player.BoardZone.SingleOrDefault(minion => minion.Card.Id == TigerToken);
        Check(tiger != null, "the spell summons a Tiger");
        Console.WriteLine($"  the Tiger after a {cost}-Cost spell: {tiger.AttackDamage}/{tiger.Health}");
        Check(tiger.AttackDamage == cost && tiger.Health == cost, $"its stats equal the spell's Cost: {cost}/{cost}, got {tiger.AttackDamage}/{tiger.Health}");
        Check(Cards.FromId(TigerToken).ATK == 1 && Cards.FromId(TigerToken).Health == 1, "the definition still reads 1/1");
    }
}
