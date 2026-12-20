using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 放大战刃（REV_509，引擎文件 Sets/League/REV_509.cs）：3 费 3/2 武器（恶魔猎手），
// 「在你的英雄攻击后，抽牌，直到你拥有三张牌。」一组断言：卡表数值与卡面文本、英雄第一刀从 1 张手牌
// 抽到 3 张（一张一张抽，正好补到 3）、手牌已有 3 张的下一刀不再抽、手牌 2 张时只补 1 张、
// 牌库跟着少、武器两刀耐久、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MagnifyingGlaiveProof
{
    private const string Id = "REV_509";

    [GroupProof("card-REV_509")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DrawsUpToThreeCardsPerAttack(2, "one hand card before the attack");
        DrawsUpToThreeCardsPerAttack(1, "no hand card besides the glaive");
        AFullHandDoesNotDraw();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 3 && card[GameTag.ATK] == 3
            && card[GameTag.DURABILITY] == 2 && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON,
            $"Magnifying Glaive is a 3 mana 3/2 Demon Hunter weapon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        Check(Text(card).Contains("After your hero attacks, draw until you have 3 cards."),
            $"its text: {Text(card)}");
    }

    // 装上武器、英雄打对面英雄一刀：手牌补到 3 张为止；手牌原来只有 before 张，这一刀抽 3-before 张。
    private static void DrawsUpToThreeCardsPerAttack(int before, string label)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hand = Enumerable.Repeat(MechanicProof.Wisp, before).Prepend(Id).ToArray();
        MechanicProof.SetHand(player, hand);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Weapon != null && player.Hero.AttackDamage == 3, $"the glaive is equipped: attack {player.Hero.AttackDamage}");
        int deck = player.DeckZone.Count;
        HeroAttackEnemyHero(game, player);
        Check(player.HandZone.Count == 3 && player.DeckZone.Count == deck - (3 - before),
            $"after the hero attack the hand is filled to 3 ({label}): hand {player.HandZone.Count}, deck {player.DeckZone.Count} (was {deck})");
        Check(player.Hero.Weapon != null && player.Hero.Weapon.Durability == 1,
            "the attack cost one durability of the glaive");
    }

    // 手牌已有 3 张：下一刀不抽（牌库不动）。
    private static void AFullHandDoesNotDraw()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int deck = player.DeckZone.Count;
        HeroAttackEnemyHero(game, player);
        Check(player.HandZone.Count == 3 && player.DeckZone.Count == deck,
            $"a full hand draws nothing: hand {player.HandZone.Count}, deck {player.DeckZone.Count} (was {deck})");
    }

    private static void HeroAttackEnemyHero(Game game, Controller player)
    {
        var task = player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == player.Opponent.Hero.Id);
        Check(task != null, "the hero can attack with the glaive");
        Check(game.Process(task), "the hero attack is accepted");
        game.DeathProcessingAndAuraUpdate();
    }

    // 冒烟：装上放大战刃打一刀，抽完牌对局照常。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        HeroAttackEnemyHero(game, player);
        Check(player.HandZone.Count == 3, "the smoke line: the hero attack drew up to three cards");
        var wisp = player.HandZone.First(c => c.Card.Id == MechanicProof.Wisp);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, wisp).Length > 0, "the game went on: the drawn wisp is playable");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
