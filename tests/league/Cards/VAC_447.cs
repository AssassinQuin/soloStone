// 恐惧的逃亡者（VAC_447，引擎文件 Sets/League/VAC_447.cs）的逐卡 proof：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class DreadDeserterProof
{
    private const string Id = "VAC_447";

    [GroupProof("card-VAC_447")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        StartedInDeckHasNoCharge();
        GeneratedCopyHasCharge();
        SummonedDirectlyHasCharge();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC,
            $"Dread Deserter is a 6 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral epic: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Has Charge if this didn't start in your deck."), $"its text: {text}");
    }

    // 起手在套牌里的那张没有冲锋：牌表顶的逃亡者开局发进手（不洗牌），打出后不能当回合攻击。
    private static void StartedInDeckHasNoCharge()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Id), MechanicProof.Deck());
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var minion = player.BoardZone.First(m => m.Card.Id == Id);
        Check(minion[GameTag.CHARGE] == 0, "the copy that started in the deck has no Charge");
        Check(!game.Process(MinionAttackTask.Any(player, minion, foe.Hero)),
            "without Charge it cannot attack the turn it is played");
    }

    // 中途生成的实体有冲锋：SetHand 直接 Entity.FromCard（Id 大于起手牌段），打出后当回合就能打脸。
    private static void GeneratedCopyHasCharge()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var minion = player.BoardZone.First(m => m.Card.Id == Id);
        Check(minion[GameTag.CHARGE] == 1, "a copy that did not start in the deck has Charge");
        Check(game.Process(MinionAttackTask.Any(player, minion, foe.Hero)), "it attacked the same turn");
        Check(foe.Hero.Damage == 6, $"the 6/6 hit the hero for {foe.Hero.Damage}");
    }

    // 直接上场的一样有冲锋。
    private static void SummonedDirectlyHasCharge()
    {
        var game = MechanicProof.NewGame();
        var minion = LeagueCardsProof.Summon(game.Player1, Id);
        Check(minion[GameTag.CHARGE] == 1, "a directly summoned copy has Charge");
    }

    // 冒烟：逃亡者加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、逃亡者有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("dread-deserter", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Dread Deserter was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
