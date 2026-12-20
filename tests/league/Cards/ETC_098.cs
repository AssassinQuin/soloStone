using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 狼人场务（ETC_098，引擎文件 Sets/League/ETC_098.cs）：3 费 3/4 的中立稀有随从，「战吼：为你的对手召唤一个
// 0/3的乐器箱。（打破乐器箱可以获得一张随机武器牌！）」一组断言：卡表数值、战吼把乐器箱召到对手场上、
// 对手战场满了不召唤、打破箱子武器进场务玩家（不是对手）的手牌、手牌满了武器烧掉、冒烟。
// 衍生物 ETC_098t 的行还没进 tokens.txt：proof 里的 ETC_098t 断言要等行生成、LeagueCards 登记后才通过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WorgenRoadieProof
{
    private const string Id = "ETC_098", Case = "ETC_098t";

    [GroupProof("card-ETC_098")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SummonsTheCaseForTheOpponent();
        FullEnemyBoardSummonsNothing();
        BreakingTheCaseGivesMeAWeapon();
        FullHandBurnsTheWeapon();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.BATTLECRY] == 1,
            $"Worgen Roadie is a 3 mana 3/4 neutral rare with a battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Summon a 0/3") && text.Contains("Instrument Case for your opponent"), $"his text: {text}");
        var caseCard = Cards.FromId(Case);
        Check(caseCard.Type == CardType.MINION && caseCard.Cost == 2 && caseCard[GameTag.ATK] == 0
            && caseCard[GameTag.HEALTH] == 3 && caseCard.Class == CardClass.NEUTRAL && caseCard.Implemented,
            $"Instrument Case is a 2 mana 0/3 neutral minion with behaviour: {caseCard.Cost} mana, {caseCard[GameTag.ATK]}/{caseCard[GameTag.HEALTH]}");
        string caseText = System.Text.RegularExpressions.Regex.Replace(caseCard.Text.Replace("[x]", ""), @"\s+", " ");
        Check(caseText.Contains("Deathrattle") && caseText.Contains("random weapon") && caseText.Contains("opponent's hand"),
            $"its text: {caseText}");
        Console.WriteLine($"  the random-weapon pool holds {WorgenRoadie.WeaponPool.Length} implemented collectible weapons");
        Check(WorgenRoadie.WeaponPool.Length > 0, "the weapon pool is not empty");
    }

    // 战吼把 0/3 乐器箱召到对手场上，我方只有场务自己；箱子进场不触发亡语，谁的手牌都没有武器。
    private static void SummonsTheCaseForTheOpponent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var caseMinion = foe.BoardZone.FirstOrDefault(m => m.Card.Id == Case);
        Check(caseMinion != null && caseMinion[GameTag.ATK] == 0 && caseMinion.Health == 3,
            $"the Instrument Case is on the opponent's board at 0/3: {foe.BoardZone.Count} minions there");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            "my board holds only Worgen Roadie");
        Check(player.HandZone.Count == 0 && foe.HandZone.All(p => p.Card.Type != CardType.WEAPON),
            "no weapon appeared before the case is broken");
    }

    // 对手战场满（7 个）：场务照样下场，乐器箱不出现。
    private static void FullEnemyBoardSummonsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        for (int i = 0; i < 7; i++) LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "Worgen Roadie is on the board");
        Check(foe.BoardZone.All(m => m.Card.Id == MechanicProof.Wisp),
            $"a full enemy board summons nothing: {foe.BoardZone.Count(m => m.Card.Id == Case)} cases");
    }

    // 打破箱子：一张随机武器进场务玩家的手牌（箱子归对手，「你对手的手牌」是箱子的视角），对手的手牌什么
    // 都没有；来的武器就是声明池里的那张（RandomCard 来路，世界抽样照同一池重抽）。
    private static void BreakingTheCaseGivesMeAWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var caseMinion = foe.BoardZone.First(m => m.Card.Id == Case);
        int myHandBefore = player.HandZone.Count, foeHandBefore = foe.HandZone.Count;
        MechanicProof.Damage(game, caseMinion, 3);
        game.DeathProcessingAndAuraUpdate();
        Check(caseMinion.Zone.Type == Zone.GRAVEYARD, "the case died of the 3 damage");
        var weapons = player.HandZone.Where(p => p.Card.Type == CardType.WEAPON).ToList();
        Check(player.HandZone.Count == myHandBefore + 1 && weapons.Count == 1,
            $"exactly one card entered my hand and it is a weapon: hand {player.HandZone.Count}, weapons {weapons.Count}");
        Check(foe.HandZone.Count == foeHandBefore, "the opponent's hand got nothing");
        Check(weapons.Count == 1 && WorgenRoadie.WeaponPool.Any(p => p.Id == weapons[0].Card.Id),
            $"the weapon {(weapons.Count == 1 ? weapons[0].Card.Id : "none")} comes from the declared weapon pool");
    }

    // 我的手牌满（10 张）：武器在进手路上烧掉，手牌还是 10 张、里面没有武器（烧掉的武器在我方墓地）。
    private static void FullHandBurnsTheWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, new[] { Id }.Concat(Enumerable.Repeat(MechanicProof.Wisp, 9)).ToArray());
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Generic.Draw(player);   // 补回第 10 张（我方牌库全是小精灵）
        Check(player.HandZone.Count == 10, $"the scenario arms a full hand: {player.HandZone.Count}");
        var caseMinion = foe.BoardZone.First(m => m.Card.Id == Case);
        MechanicProof.Damage(game, caseMinion, 3);
        game.DeathProcessingAndAuraUpdate();
        Check(caseMinion.Zone.Type == Zone.GRAVEYARD, "the case died");
        Check(player.HandZone.Count == 10 && player.HandZone.All(p => p.Card.Type != CardType.WEAPON),
            "a full hand burns the weapon on its way in: hand stays 10 with no weapon");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("worgen-roadie", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Worgen Roadie was played in the smoke games");
        Console.WriteLine($"  Worgen Roadie was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
