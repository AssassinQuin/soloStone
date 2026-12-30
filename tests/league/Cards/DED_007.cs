// 迪菲亚炸鱼手（DED_007，引擎文件 Sets/League/DED_007.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class DefiasBlastfisherProof
{
    private const string Id = "DED_007";

    [GroupProof("card-DED_007")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OneHitWithoutBeasts();
        EachBeastAddsOneHit();
        OnlyBeastsCount();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.HUNTER && card.Rarity == Rarity.COMMON,
            $"Defias Blastfisher is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} hunter common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Deal 2 damage to a random enemy. Repeat for each "), $"its text: {text}");
    }

    // 场上没有野兽：只有本体一段，恰好轰两点，且只落在敌人身上。
    private static void OneHitWithoutBeasts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 5);
        int enemiesBefore = foe.Hero.Health + foe.BoardZone.Sum(m => m.Health);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int drop = enemiesBefore - (foe.Hero.Health + foe.BoardZone.Sum(m => m.Health));
        Check(drop == 2 && foe.BoardZone.Count(m => m.Health < 7) + (foe.Hero.Health == 30 ? 0 : 1) == 1,
            $"one blast of 2 lands on exactly one enemy: drop {drop}, board {Board(foe)}, foe hero {foe.Hero.Health}");
        Check(player.Hero.Health == 30, $"own side untouched: own hero {player.Hero.Health}, board {Board(player)}");
    }

    // 两只野兽在场：本体一段加两段，三段全进敌人（对面只有英雄），共六点。
    private static void EachBeastAddsOneHit()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, MechanicProof.Boar);
        LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 5);
        int enemiesBefore = foe.Hero.Health + foe.BoardZone.Sum(m => m.Health);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int drop = enemiesBefore - (foe.Hero.Health + foe.BoardZone.Sum(m => m.Health));
        Check(drop == 6, $"boar plus raptor make three blasts of 2: drop {drop}, foe hero {foe.Hero.Health}");
    }

    // 只有野兽进段数：加上自己的非野兽随从，段数还是野兽数加一。
    private static void OnlyBeastsCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, MechanicProof.Boar);
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 5);
        int enemiesBefore = foe.Hero.Health + foe.BoardZone.Sum(m => m.Health);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int drop = enemiesBefore - (foe.Hero.Health + foe.BoardZone.Sum(m => m.Health));
        Check(drop == 4, $"a non-beast ally adds no blast: drop {drop}, foe hero {foe.Hero.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("defias-blastfisher", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Defias Blastfisher");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
