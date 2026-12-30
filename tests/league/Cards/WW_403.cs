// 袋底藏沙（WW_403，引擎文件 Sets/League/WW_403.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
internal static class PocketSandProof
{
    private const string Id = "WW_403";
    private const string Sand = "WW_403e";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2

    [GroupProof("card-WW_403")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NeedsATarget();
        DealsThreeToAnyCharacter();
        OpeningHandIsNotQuickdraw();
        QuickdrawRaisesTheNextCardByOne();
        TheDebuffCoversTheCardThatGetsPlayed();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON,
            $"Pocket Sand is a 2 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} demonhunter common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deal $3 damage. Quickdraw: Your opponent's next card costs ("), $"its text: {text}");
        // 快枪附魔（WW_403e）是运行时构造的定义（REV_316e 的同一条）：在卡表里查得到、
        // 行为声明在卡表实例上、且没有联赛行。
        var sand = Cards.FromId(Sand);
        Check(sand != null && sand.Power != null && sand.Implemented
            && !SabberStoneCore.Loader.LeagueFacts.HasCardTableRow(Sand),
            "the Quickdraw enchantment declares its behaviour on the runtime card-table instance");
        Check(sand.Type == CardType.ENCHANTMENT && sand.Text.Contains("Your next card costs (1) more."),
            $"the Quickdraw enchantment carries the retail text: {sand.Text}");
    }

    // 目标必需：对手英雄与敌我随从都是合法目标，但没有目标放不出去。
    private static void NeedsATarget()
    {
        var game = ProofScaffold.NewGame(CardClass.DEMONHUNTER);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);   // 2 费牌要有得付，选项生成才认它
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target != null),
            $"Pocket Sand is offered only with a target ({options.Length} options)");
        Check(options.Any(t => t.Target == foe.Hero), "the enemy hero is a legal target");
    }

    // $3 伤害：随从吃 3；对英雄打也吃 3。
    private static void DealsThreeToAnyCharacter()
    {
        var game = ProofScaffold.NewGame(CardClass.DEMONHUNTER);
        var player = game.Player1;
        var minion = ProofScaffold.Summon(game.Player2, MechanicProof.Taunt);   // 3/5
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), minion);
        Check(minion.Damage == 3, $"the minion took 3 damage: {minion.Damage}");

        game = ProofScaffold.NewGame(CardClass.DEMONHUNTER);
        player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 3, $"the enemy hero took 3 damage: {game.Player2.Hero.Damage}");
    }

    // 开局手牌里的袋底藏沙不是快枪：对手手牌费用照旧。
    private static void OpeningHandIsNotQuickdraw()
    {
        var game = ProofScaffold.NewGame(CardClass.DEMONHUNTER, null, null, null, new[] { Id });
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        ProofScaffold.SetHand(foe, "CS2_168", "CS2_168");   // 1 费随从两张
        Check(FoeCard(foe).Cost == 1, "the setup puts 1-mana cards in the opponent's hand");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(FoeCard(foe).Cost == 1,
            $"played from the opening hand it is not Quickdraw: the next card still costs {FoeCard(foe).Cost}");
        Check(ProofScaffold.Enchantments(foe, Sand) == 0, "no Quickdraw enchantment is attached");
    }

    // 这一回合抽进手的才是快枪：对手手牌每张 +1 费。
    private static void QuickdrawRaisesTheNextCardByOne()
    {
        var game = ProofScaffold.NewGame(CardClass.DEMONHUNTER);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        MechanicProof.SetHand(player, Id);
        ProofScaffold.SetHand(foe, "CS2_168", "CS2_168");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(FoeCard(foe).Cost == 2,
            $"Quickdraw: the opponent's next card costs {FoeCard(foe).Cost} mana");
        Check(ProofScaffold.Enchantments(foe, Sand) == 1, "the Quickdraw enchantment sits on the opponent");
    }

    // 「下一张」就是正打出的那张：对手打出一张 1 费牌付 2 费，之后剩下的牌回到原价。
    private static void TheDebuffCoversTheCardThatGetsPlayed()
    {
        var game = ProofScaffold.NewGame(CardClass.DEMONHUNTER);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        MechanicProof.SetHand(player, Id);
        ProofScaffold.SetHand(foe, "CS2_168", "CS2_168");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        MechanicProof.EndTurn(player);
        ProofScaffold.Play(game, foe, "CS2_168");
        Check(foe.UsedMana == 2, $"the card the opponent plays pays the +1: {foe.UsedMana} mana for a 1-mana card");
        Check(FoeCard(foe).Cost == 1,
            $"the debuff is spent: the next card is back to {FoeCard(foe).Cost} mana");
    }

    // 对手手牌里的一张 1 费随从（两张同名，读第一张）。
    private static IPlayable FoeCard(Controller foe) => foe.HandZone.First(c => c.Card.Id == "CS2_168");

    private static void Smoke()
    {
        // 冒烟局用恶魔猎手英雄（MechanicProof.Smoke 的默认英雄是猎人，装不了恶魔猎手法术）。
        var deck = ProofScaffold.SmokeDeck(Cards.FromId("HERO_10").AssetId, "pocketsand-smoke",
            new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        var run = MechanicProof.SmokeList("pocket sand", deck, null, 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Pocket Sand was played in the smoke games");
        Console.WriteLine($"  Pocket Sand was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
