using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 刃缚精锐（TOY_913t3，引擎文件 Sets/League/TOY_913t3.cs）：5 费 7/4，初版印刷，
// 「Battlecry: If your hero attacked this turn, deal 4 damage.」。
// 一张牌一组断言：卡表数值（初版 7 点攻击，现代是 6）、英雄攻击过时战吼打 4 点（目标任意角色）、
// 没攻击过时无目标可选、打出不空费、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_913t3Proof
{
    private const string Id = "TOY_913t3";
    private const string Axe = "CS2_106";   // 2 费 3/2 武器，给英雄一次攻击用

    [GroupProof("card-TOY_913t3")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DealsFourAfterHeroAttacked();
        NoTargetBeforeTheHeroAttacked();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.FREE && !card.Collectible && card[GameTag.BATTLECRY] == 1
            && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 4,
            $"Glaivebound Adept is a 5 mana 7/4 with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 英雄攻击过（武器打敌方英雄 3 点）之后打出：战吼给敌方英雄 4 点，共 7 点。
    private static void DealsFourAfterHeroAttacked()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Axe);
        MechanicProof.Play(player, MechanicProof.InHand(player, Axe));
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks with the weapon");
        Check(foe.Hero.Health == 27, $"the weapon dealt 3: {foe.Hero.Health} health");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Health == 23, $"the Battlecry dealt 4: {foe.Hero.Health} health");
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1, "the Adept is on the board");
    }

    // 英雄本回合没攻击过：不出目标箭头，照常打出（7/4 上场），谁都不掉血。
    private static void NoTargetBeforeTheHeroAttacked()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var source = MechanicProof.InHand(player, Id);
        var offered = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, source);
        Check(offered.Length > 0 && offered.All(t => t.Target == null),
            $"no target is offered before the hero attacked: {offered.Length} plays, targets "
            + string.Join(", ", offered.Select(t => t.Target?.Id ?? -1)));
        MechanicProof.Play(player, source);
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 1 && foe.Hero.Health == 30,
            $"the Adept entered play and nobody was damaged: foe hero {foe.Hero.Health}");
        Check(player.RemainingMana == 5, $"5 Mana was paid: {player.RemainingMana} left");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("glaivebound-adept-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Glaivebound Adept was played in the smoke games");
        Console.WriteLine("  Glaivebound Adept was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
